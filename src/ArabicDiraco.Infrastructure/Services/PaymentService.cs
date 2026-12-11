using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ArabicDiraco.Application.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class PaymentService : IPaymentService
{
    private readonly IApplicationDbContext _db;
    private readonly IAuditService _auditService;
    private readonly IEmailService _emailService;
    private readonly PaymentOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly IPaymentAvailability _availability;

    /// <summary>The only provider this service can record payments for: no money moves, so it is refused in production.</summary>
    public const string SimulatedProvider = "Simulated";

    public PaymentService(
        IApplicationDbContext db,
        IAuditService auditService,
        IEmailService emailService,
        IOptions<PaymentOptions> options,
        IHostEnvironment environment,
        IPaymentAvailability availability)
    {
        _availability = availability;
        _db = db;
        _auditService = auditService;
        _emailService = emailService;
        _options = options.Value;
        _environment = environment;
    }

    /// <summary>
    /// Why a payment can't be recorded now, or null. The provider comes from the server's configuration, never from the
    /// request. No real provider is integrated yet, so outside development and tests every payment is refused rather
    /// than marked paid without money moving.
    /// </summary>
    public static string? RefusalReason(PaymentOptions options, bool isProduction)
    {
        if (!options.PaymentsEnabled) return "Payments are switched off.";
        if (!string.Equals(options.Provider, SimulatedProvider, StringComparison.OrdinalIgnoreCase))
            return $"The payment provider \"{options.Provider}\" isn't connected yet, so no payment can be taken.";
        if (isProduction) return "Simulated payments are not allowed in production.";
        return null;
    }

    public async Task<Result<PaymentDto>> ProcessPaymentAsync(Guid userId, CreatePaymentRequest request, CancellationToken ct = default)
    {
        var refusal = _availability.RefusalReason();
        if (refusal != null)
            return Result<PaymentDto>.Failure(refusal);

        if (request.Amount <= 0)
            return Result<PaymentDto>.Failure("Payment amount must be greater than zero.");

        // Idempotency check
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var existingPayment = await _db.Payments
                .FirstOrDefaultAsync(p => p.IdempotencyKey == request.IdempotencyKey && p.UserId == userId, ct);

            if (existingPayment != null)
            {
                return Result<PaymentDto>.Success(MapToDto(existingPayment));
            }
        }

        var payment = new Payment
        {
            UserId = userId,
            CreatorId = request.CreatorId,
            Amount = request.Amount,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "EUR" : request.Currency.ToUpperInvariant(),
            Status = PaymentStatus.Paid, // Completed/Authorized in payment abstraction
            Provider = SimulatedProvider, // decided by the server, not by the request
            ProviderPaymentId = $"tx_sim_{Guid.NewGuid():N}",
            IdempotencyKey = request.IdempotencyKey,
            Description = request.Description ?? "Arabic Diraco platform digital purchase"
        };

        _db.Payments.Add(payment);

        // Immutable financial transaction record
        var financialTx = new FinancialTransaction
        {
            CreatorId = request.CreatorId,
            UserId = userId,
            Type = TransactionType.Charge,
            Amount = payment.Amount,
            Currency = payment.Currency,
            ReferenceId = payment.ProviderPaymentId,
            Description = payment.Description
        };
        _db.FinancialTransactions.Add(financialTx);

        // If payment is for a creator, allocate earnings with platform fee
        if (request.CreatorId.HasValue)
        {
            var feeRate = 0.10m; // 10% platform fee
            var platformFee = Math.Round(payment.Amount * feeRate, 2);
            var netAmount = payment.Amount - platformFee;

            var earning = new CreatorEarning
            {
                CreatorId = request.CreatorId.Value,
                Source = EarningSource.Purchase,
                GrossAmount = payment.Amount,
                PlatformFee = platformFee,
                NetAmount = netAmount,
                Currency = payment.Currency,
                Status = "Available",
                ReferenceId = payment.ProviderPaymentId
            };
            _db.CreatorEarnings.Add(earning);

            var creatorProfile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == request.CreatorId.Value, ct);
            if (creatorProfile != null)
            {
                creatorProfile.TotalRevenue += payment.Amount;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PaymentProcessed", nameof(Payment), payment.Id.ToString(), new { Amount = payment.Amount, Currency = payment.Currency }, ct);

        var user = await _db.Users.FindAsync([userId], ct);
        if (user != null)
        {
            await _emailService.SendPaymentReceiptAsync(user.Email, payment.ProviderPaymentId, payment.Amount, payment.Currency, ct);
        }

        return Result<PaymentDto>.Success(MapToDto(payment));
    }

    public async Task<PaymentDto?> GetPaymentByIdAsync(Guid paymentId, Guid requesterId, bool requesterIsAdmin, CancellationToken ct = default)
    {
        var payment = await _db.Payments.FindAsync([paymentId], ct);
        // Only the payer, the creator paid, or an administrator may see a payment; anyone else gets "not found".
        if (payment == null || !(requesterIsAdmin || payment.UserId == requesterId || payment.CreatorId == requesterId)) return null;
        return MapToDto(payment);
    }

    public async Task<Result> ProcessWebhookAsync(string provider, string? signature, string payloadJson, CancellationToken ct = default)
    {
        // 1. Signature: an HMAC-SHA256 of the body with the configured webhook secret. Without a secret, only
        //    development and tests accept unsigned test events; production refuses them.
        var signatureError = VerifyWebhookSignature(_options.WebhookSecret, signature, payloadJson, _environment.IsProduction());
        if (signatureError != null)
            return Result.Failure(signatureError);

        // 2. Extract EventId and Payload Hash for idempotency
        var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson)));
        var eventId = $"evt_{payloadHash[..16]}";

        var alreadyProcessed = await _db.WebhookEventRecords
            .AnyAsync(w => w.Provider == provider && w.EventId == eventId, ct);

        if (alreadyProcessed)
        {
            // Idempotent: return success without re-processing duplicate events
            return Result.Success();
        }

        var webhookRecord = new WebhookEventRecord
        {
            Provider = provider,
            EventId = eventId,
            EventType = "charge.succeeded",
            PayloadHash = payloadHash,
            ProcessedAtUtc = DateTime.UtcNow
        };
        _db.WebhookEventRecords.Add(webhookRecord);

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("WebhookProcessed", nameof(WebhookEventRecord), eventId, new { Provider = provider }, ct);

        return Result.Success();
    }

    /// <summary>Null when the signature is acceptable, otherwise why not. Compared in constant time.</summary>
    public static string? VerifyWebhookSignature(string? secret, string? signature, string payload, bool isProduction)
    {
        if (string.IsNullOrWhiteSpace(secret))
            return isProduction ? "Webhooks are refused: no webhook secret is configured." : null;
        if (string.IsNullOrWhiteSpace(signature))
            return "Missing webhook signature header.";
        var given = signature.Trim();
        if (given.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)) given = given[7..];
        byte[] givenBytes;
        try { givenBytes = Convert.FromHexString(given); }
        catch (FormatException) { return "Invalid webhook signature."; }
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));
        return CryptographicOperations.FixedTimeEquals(expected, givenBytes) ? null : "Invalid webhook signature.";
    }

    private static PaymentDto MapToDto(Payment p) => new(
        p.Id,
        p.UserId,
        p.CreatorId,
        p.Amount,
        p.Currency,
        p.Status,
        p.Provider,
        p.ProviderPaymentId,
        p.IdempotencyKey,
        p.Description,
        p.CreatedAtUtc
    );
}

/// <summary>The server's answer to "can money be taken now", from the payment configuration and the environment.</summary>
public sealed class PaymentAvailability : IPaymentAvailability
{
    private readonly PaymentOptions _options;
    private readonly IHostEnvironment _environment;

    public PaymentAvailability(IOptions<PaymentOptions> options, IHostEnvironment environment)
    {
        _options = options.Value;
        _environment = environment;
    }

    public string? RefusalReason() => PaymentService.RefusalReason(_options, _environment.IsProduction());
}
