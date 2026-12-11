using System;
using System.Collections;
using Playlio.Auth;

namespace Playlio.Profiles
{
    /// <summary>
    /// Where profiles are stored: MockProfileBackend (on this device, for testing and guests)
    /// or PlaylioProfileApiClient (the real Lootlio server). Both reply in one internal shape
    /// (the API client converts the server's JSON):
    /// List -> { "players": [...], "activeProfileId" }, Create/Update -> { "player": {...} },
    /// Delete / Activate -> { "success": true }. Errors -> { "error": "...", "message": "..." }.
    /// </summary>
    public interface IProfileBackend
    {
        IEnumerator List(string accountId, Action<ApiResult> done);
        IEnumerator Create(string accountId, PlayerProfile profile, Action<ApiResult> done);
        IEnumerator Update(string accountId, PlayerProfile profile, Action<ApiResult> done);
        IEnumerator Delete(string accountId, string profileId, Action<ApiResult> done);
        /// <summary>Makes this the active profile (scores and purchases go to it).</summary>
        IEnumerator Activate(string accountId, string profileId, Action<ApiResult> done);
    }
}
