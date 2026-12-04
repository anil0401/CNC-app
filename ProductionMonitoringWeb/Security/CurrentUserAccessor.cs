using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace AnilAndonV2.Security
{
    /// <summary>
    /// Replaces the old WinForms static CurrentUser class. That approach only
    /// worked because a desktop app has exactly one logged-in user per process;
    /// a web app can have many concurrent users, so this is a scoped
    /// (per-circuit/per-request) service instead, populated from the
    /// authenticated user's claims (set at login by AccountController/Login.razor
    /// via cookie authentication).
    /// </summary>
    public class CurrentUserAccessor
    {
        private readonly AuthenticationStateProvider authStateProvider;

        public int UserId { get; private set; }
        public string Username { get; private set; } = "Unknown";
        public string Role { get; private set; } = "";
        public bool IsAdmin => Role == "Admin";
        public bool IsLoaded { get; private set; }

        public CurrentUserAccessor(AuthenticationStateProvider authStateProvider)
        {
            this.authStateProvider = authStateProvider;
        }

        public async Task LoadAsync()
        {
            if (IsLoaded) return;

            var state = await authStateProvider.GetAuthenticationStateAsync();
            var user = state.User;

            if (user?.Identity?.IsAuthenticated == true)
            {
                Username = user.Identity.Name ?? "Unknown";
                Role = user.FindFirst(ClaimTypes.Role)?.Value ?? "Operator";
                int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int uid);
                UserId = uid;
            }

            IsLoaded = true;
        }
    }
}
