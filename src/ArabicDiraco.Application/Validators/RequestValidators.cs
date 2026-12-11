using FluentValidation;
using ArabicDiraco.Application.DTOs;

namespace ArabicDiraco.Application.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Username).NotEmpty().MinimumLength(3).MaximumLength(50).Matches(@"^[a-zA-Z0-9_-]+$");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.EmailOrUsername)
                       || !string.IsNullOrWhiteSpace(x.Email)
                       || !string.IsNullOrWhiteSpace(x.Username))
            .WithMessage("Email or username is required.");
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class CreateArticleRequestValidator : AbstractValidator<CreateArticleRequest>
{
    public CreateArticleRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Summary).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Content).NotEmpty();
    }
}

public class CreatePodcastRequestValidator : AbstractValidator<CreatePodcastRequest>
{
    public CreatePodcastRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(4000);
    }
}

public class CreateEpisodeRequestValidator : AbstractValidator<CreateEpisodeRequest>
{
    public CreateEpisodeRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AudioFileUrl).NotEmpty();
        RuleFor(x => x.DurationSeconds).GreaterThan(0);
        RuleFor(x => x.EpisodeNumber).GreaterThanOrEqualTo(0);
    }
}

public class CreateAudioTrackRequestValidator : AbstractValidator<CreateAudioTrackRequest>
{
    public CreateAudioTrackRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AudioFileUrl).NotEmpty();
        RuleFor(x => x.DurationSeconds).GreaterThan(0);
    }
}

public class CreateRadioStationRequestValidator : AbstractValidator<CreateRadioStationRequest>
{
    public CreateRadioStationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.StreamUrl).NotEmpty();
    }
}

public class CreateBookRequestValidator : AbstractValidator<CreateBookRequest>
{
    public CreateBookRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.AuthorNames).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty();
    }
}

public class CreatePlaylistRequestValidator : AbstractValidator<CreatePlaylistRequest>
{
    public CreatePlaylistRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
    }
}

public class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentRequestValidator()
    {
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

public class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1500);
    }
}
