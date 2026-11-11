using System;
using System.Collections;
using Playlio.Auth;

namespace Playlio.Profiles
{
    /// <summary>
    /// Where profiles are stored: MockProfileBackend (on this device, for testing and guests)
    /// or PlaylioProfileApiClient (the real server). Replies use the same JSON as the server:
    /// List -> { "players": [...] }, Create/Update -> { "player": {...} }, Delete -> { "success": true }.
    /// Errors -> { "code": "...", "message": "..." } with an HTTP-like status code.
    /// </summary>
    public interface IProfileBackend
    {
        IEnumerator List(string accountId, Action<ApiResult> done);
        IEnumerator Create(string accountId, PlayerProfile profile, Action<ApiResult> done);
        IEnumerator Update(string accountId, PlayerProfile profile, Action<ApiResult> done);
        IEnumerator Delete(string accountId, string profileId, Action<ApiResult> done);
    }
}
