using System;
using Newtonsoft.Json.Linq;

namespace Lootlio.Api
{
    /// <summary>
    /// Reads the server's error replies. The API has two styles:
    ///   game routes:  { "error": "email_in_use", "message": "..." }
    ///   store routes: { "error": { "code": "...", "message": "..." } }
    /// Better Auth routes may also answer { "code": "...", "message": "..." }.
    /// </summary>
    public static class LootlioApiError
    {
        public static bool TryParse(string body, out string code, out string message)
        {
            code = null;
            message = null;
            if (string.IsNullOrWhiteSpace(body))
                return false;
            string trimmed = body.Trim();
            if (!trimmed.StartsWith("{", StringComparison.Ordinal))
                return false;

            JObject root;
            try
            {
                root = JObject.Parse(trimmed);
            }
            catch (Exception)
            {
                return false;
            }

            JToken error = root["error"];
            if (error != null && error.Type == JTokenType.Object)
            {
                code = (string)error["code"];
                message = (string)error["message"];
            }
            else if (error != null && error.Type == JTokenType.String)
            {
                code = (string)error;
                message = (string)root["message"];
            }
            else
            {
                code = (string)root["code"];
                message = (string)root["message"];
            }

            return !string.IsNullOrEmpty(code) || !string.IsNullOrEmpty(message);
        }

        /// <summary>A short message a player can understand, for an error code / HTTP status.</summary>
        public static string Friendly(string code, long status, string serverMessage)
        {
            if (status == 0)
                return "Can't reach the server. Check your internet connection.";

            switch ((code ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "email_in_use":
                case "user_already_exists":
                    return "That email is already in use. Try signing in.";
                case "invalid_credentials":
                case "invalid_email_or_password":
                    return "Wrong email or password.";
                case "signup_disabled":
                    return "No account yet. Open Sign Up, accept the terms, then try again.";
                case "account_not_linked":
                    return "This email already has an account. Sign in with email first.";
                case "parental_consent_required":
                    return "This purchase needs a parent's permission.";
                case "service_unavailable":
                    return "This purchase is not available on this device yet.";
                case "country_required":
                    return "Set your country in your profile first.";
                case "profile_limit_reached":
                case "max_profiles":
                    return "You already have the maximum of 6 profiles.";
                case "validation_error":
                case "invalid_request":
                    return string.IsNullOrEmpty(serverMessage) ? "Please check what you entered." : serverMessage;
            }

            if (status == 401)
                return "Please sign in again.";
            if (status == 403)
                return string.IsNullOrEmpty(serverMessage) ? "You are not allowed to do that." : serverMessage;
            if (status == 404)
                return "Not found on the server.";
            if (status == 429)
                return "Too many attempts. Please wait a moment.";
            if (status == 503)
                return "This is not available yet. Please try again later.";
            if (!string.IsNullOrEmpty(serverMessage))
                return serverMessage;
            return "Something went wrong (HTTP " + status + ").";
        }
    }
}
