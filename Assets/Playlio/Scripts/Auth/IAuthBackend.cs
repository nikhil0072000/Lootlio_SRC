using System;
using System.Collections;

namespace Playlio.Auth
{
    /// <summary>
    /// The account server the game talks to. Two implementations:
    /// - PlaylioApiClient: the real Lootlio server ("mode": "live").
    /// - MockAuthBackend: an offline fake for testing ("mode": "mock").
    /// Both answer with the same ApiResult shapes, so PlaylioAuthService works with either.
    /// Successful sign-in / sign-up replies carry { "token", "player" }; the backend stores the token.
    /// </summary>
    public interface IAuthBackend
    {
        bool HasStoredSession { get; }
        void ClearSession();
        IEnumerator GetProviders(Action<ApiResult> done);
        IEnumerator SignUpEmail(string displayName, string email, string password, bool acceptedTerms, Action<ApiResult> done);
        IEnumerator SignInEmail(string email, string password, Action<ApiResult> done);
        IEnumerator SignInSocial(string provider, string idToken, bool requestSignUp, Action<ApiResult> done);
        IEnumerator RequestPasswordReset(string email, Action<ApiResult> done);
        IEnumerator GetSession(Action<ApiResult> done);
        IEnumerator SignOut(Action<ApiResult> done);
    }
}
