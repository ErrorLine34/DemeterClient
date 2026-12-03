using Demeter.Client.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;

namespace Demeter.Client.Services
{
    // these mirror the server DTOs
    public sealed record LoginRequest(string Identifier, string Password);
    public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAt);
    public sealed record RegisterRequest(string Username, string Email, string Password, string? DisplayName);
    public sealed record ForgotPasswordRequest(string Email);
    public sealed record ResetPasswordRequest(string UserId, string Token, string NewPassword);

    internal sealed record ErrorBody(
        string? ErrorCode,
        string? ErrorMessage,
        string? Message,
        Dictionary<string, string[]>? Errors);

    public sealed record LoginResult(bool Succeeded, string? Error = null);

    // Outcome of a server call
    public sealed record ApiResult(
        bool Succeeded,
        string? Error = null,
        IReadOnlyDictionary<string, string[]>? FieldErrors = null)
    {
        // The server messages for one form field, or null
        public string? FieldError(string field) =>
            FieldErrors is not null && FieldErrors.TryGetValue(field, out var messages)
                ? string.Join(" ", messages)
                : null;
    }

    public sealed class AuthService(HttpClient http, IHttpContextAccessor contextAccessor)
    {
        // Bearer token for later requests
        public string? Token { get; private set; }
        public DateTimeOffset? ExpiresAt { get; private set; }

        public async Task<LoginResult> LoginAsync(string identifier, string password, CancellationToken ct = default)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.PostAsJsonAsync("login", new LoginRequest(identifier, password), ct);
            }
            catch (HttpRequestException)
            {
                return new LoginResult(false, UnreachableMessage);
            }

            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken: ct);
                if (body is null) return new LoginResult(false, "Unexpected response from the server.");

                if (!await CreateBrowserSessionAsync(body, ct))
                {
                    return new LoginResult(
                        false,
                        "Could not establish your session.");
                }

                return new LoginResult(true);
            }

            return new LoginResult(false, (await ReadFailureAsync(response, ct)).Error);
        }

        // 201 on success
        public Task<ApiResult> RegisterAsync(
            string username, string email, string password, string? displayName, CancellationToken ct = default) =>
            PostAsync("register", new RegisterRequest(username, email, password, displayName), ct);

        public Task<ApiResult> ForgotPasswordAsync(string email, CancellationToken ct = default) =>
            PostAsync("email/forgot-password", new ForgotPasswordRequest(email), ct);

        public Task<ApiResult> ResetPasswordAsync(
            string userId, string token, string newPassword, CancellationToken ct = default) =>
            PostAsync("email/reset-password", new ResetPasswordRequest(userId, token, newPassword), ct);

        private const string UnreachableMessage = "Can't reach the server. Please try again.";

        private async Task<ApiResult> PostAsync<T>(string path, T body, CancellationToken ct)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.PostAsJsonAsync(path, body, ct);
            }
            catch (HttpRequestException)
            {
                return new ApiResult(false, UnreachableMessage);
            }

            return response.IsSuccessStatusCode ? new ApiResult(true) : await ReadFailureAsync(response, ct);
        }

        private static async Task<ApiResult> ReadFailureAsync(HttpResponseMessage response, CancellationToken ct)
        {
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new ApiResult(false, "Too many attempts. Please wait a moment and try again.");

            ErrorBody? body = null;
            try { body = await response.Content.ReadFromJsonAsync<ErrorBody>(cancellationToken: ct); }
            catch { }

            if (body?.Errors is { Count: > 0 })
                return new ApiResult(false, null, new Dictionary<string, string[]>(body.Errors, StringComparer.OrdinalIgnoreCase));

            return new ApiResult(false, body?.ErrorMessage ?? body?.Message ?? "Something went wrong. Please try again.");
        }

        private async Task<bool> CreateBrowserSessionAsync(
            LoginResponse session,
            CancellationToken ct)
        {
            var context = contextAccessor.HttpContext;

            if (context is null)
                return false;

            using var request = new HttpRequestMessage(
                HttpMethod.Get, "me");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", session.Token);

            using var response = await http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
                return false;

            var profile = await response.Content
                .ReadFromJsonAsync<UserProfileResponse>(
                    cancellationToken: ct);

            if (string.IsNullOrWhiteSpace(profile?.Username))
                return false;

            var claims = new[]
            {
                new Claim(ClaimTypes.Name, profile.Username),
                new Claim("DisplayName", profile.DisplayName ?? "")
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var cookieExpiration = DateTimeOffset.UtcNow.AddDays(7);

            var properties = new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = false,
                ExpiresUtc = session.ExpiresAt < cookieExpiration
                    ? session.ExpiresAt
                    : cookieExpiration
            };

            properties.StoreTokens(new[]
            {
                new AuthenticationToken
                {
                    Name = "access_token",
                    Value = session.Token
                }
            });

            await context.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                properties);

            return true;
        }
    }
}