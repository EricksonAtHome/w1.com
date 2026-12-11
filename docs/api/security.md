# Developer Security Best Practices

1. **Keep Secrets Confidential**: Never commit API keys or `Client Secret` tokens to public git repositories, frontend JavaScript, or mobile application binaries.
2. **Use PKCE for Native Clients**: Mobile and browser clients must always use the OAuth 2.0 Authorization Code flow with PKCE without a client secret.
3. **Validate Webhook Signatures**: Always compute the HMAC-SHA256 signature using your webhook secret to ensure events originated from Arabic Diraco.
4. **Isolate Environments**: Use Sandbox credentials exclusively during automated testing and staging deployments.
5. **Implement Idempotency**: Use the `Idempotency-Key` header on critical payment or mutation writes to prevent duplicate operations during network timeouts.
