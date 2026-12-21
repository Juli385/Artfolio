using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace BlazorApp.Services
{
    public class CustomAuthStateProvider : AuthenticationStateProvider
    {
        private readonly TokenService _token;

        public CustomAuthStateProvider(TokenService token) => _token = token;

        public override Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            var identity = new ClaimsIdentity();
            if (!string.IsNullOrEmpty(_token.Token))
            {
                var payload = _token.Token.Split('.')[1];
                payload = payload.Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));

                using var doc = JsonDocument.Parse(json);
                var claims = new List<Claim>();

                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    var key = prop.Name;
                    var val = prop.Value.ToString() ?? "";

                    if (key == "http://microsoft.com" || key == "role")
                    {
                        claims.Add(new Claim(ClaimTypes.Role, val));
                    }
                    else if (key == "http://xmlsoap.org")
                    {
                        claims.Add(new Claim(ClaimTypes.Email, val));
                    }
                    else
                    {
                        claims.Add(new Claim(key, val));
                    }
                }

                var emailClaim = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
                if (!string.IsNullOrEmpty(emailClaim) && !claims.Any(c => c.Type == ClaimTypes.Name))
                {
                    claims.Add(new Claim(ClaimTypes.Name, emailClaim));
                }

                identity = new ClaimsIdentity(claims, "jwt");
            }
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity)));
        }

        public void MarkAuthentication()
        {
            NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        }

        public void MarkLoggedOut()
        {
            _token.Token = null;
            NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        }
    }
}
