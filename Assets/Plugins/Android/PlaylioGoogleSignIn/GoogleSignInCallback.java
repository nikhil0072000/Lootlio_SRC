package com.playlio.auth;

/**
 * Result of GoogleSignInBridge.signIn, implemented in C# by an AndroidJavaProxy
 * (Playlio.Auth.Social.GoogleNativeTokenProvider). onError("") means the player cancelled.
 */
public interface GoogleSignInCallback {
    void onToken(String idToken);

    void onError(String message);
}
