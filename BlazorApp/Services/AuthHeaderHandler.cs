using System.Net.Http.Headers;
namespace BlazorApp.Services
{
    public class AuthHeaderHandler : DelegatingHandler
    {
        private readonly TokenService _token;

        public AuthHeaderHandler(TokenService token) => _token = token;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            if (!string.IsNullOrEmpty(_token.Token))
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", _token.Token);

            return base.SendAsync(request, ct);
        }
    }
}
