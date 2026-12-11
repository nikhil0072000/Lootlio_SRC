package com.playlio.auth;

import android.app.Activity;
import android.os.CancellationSignal;
import android.util.Log;

import androidx.core.content.ContextCompat;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.NoCredentialException;

import com.google.android.libraries.identity.googleid.GetGoogleIdOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

/**
 * Native Google sign-in for Unity with Android Credential Manager (androidx.credentials + googleid).
 * Libraries come from Assets/Playlio/Editor/PlaylioSignInDependencies.xml (EDM4U -> Gradle).
 * Returns a Google ID token whose audience is the WEB client ID (the server's GOOGLE_CLIENT_ID).
 * The token is never logged.
 */
public final class GoogleSignInBridge {
    private static final String TAG = "PlaylioGoogleSignIn";

    private GoogleSignInBridge() {
    }

    /** Called from C# (GoogleNativeTokenProvider). Safe to call from any thread. */
    public static void signIn(final Activity activity, final String webClientId, final GoogleSignInCallback callback) {
        if (activity == null || callback == null) {
            return;
        }
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                start(activity, webClientId, callback);
            }
        });
    }

    private static void start(Activity activity, String webClientId, final GoogleSignInCallback callback) {
        try {
            GetGoogleIdOption option = new GetGoogleIdOption.Builder()
                    .setServerClientId(webClientId)
                    .setFilterByAuthorizedAccounts(false)
                    .setAutoSelectEnabled(true)
                    .build();
            GetCredentialRequest request = new GetCredentialRequest.Builder()
                    .addCredentialOption(option)
                    .build();

            CredentialManager manager = CredentialManager.create(activity);
            manager.getCredentialAsync(
                    activity,
                    request,
                    new CancellationSignal(),
                    ContextCompat.getMainExecutor(activity),
                    new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                        @Override
                        public void onResult(GetCredentialResponse response) {
                            deliver(response, callback);
                        }

                        @Override
                        public void onError(GetCredentialException e) {
                            fail(e, callback);
                        }
                    });
        } catch (Exception e) {
            Log.w(TAG, "Could not start Google sign-in: " + e.getClass().getSimpleName());
            callback.onError("Google sign-in is not available on this phone.");
        }
    }

    private static void deliver(GetCredentialResponse response, GoogleSignInCallback callback) {
        Credential credential = response.getCredential();
        if (credential instanceof CustomCredential
                && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType())) {
            try {
                GoogleIdTokenCredential google = GoogleIdTokenCredential.createFrom(credential.getData());
                callback.onToken(google.getIdToken());
                return;
            } catch (Exception e) {
                Log.w(TAG, "Google credential could not be read: " + e.getClass().getSimpleName());
            }
        }
        callback.onError("Google did not return a sign-in token.");
    }

    private static void fail(GetCredentialException e, GoogleSignInCallback callback) {
        if (e instanceof GetCredentialCancellationException) {
            callback.onError("");   // the player closed the sheet
        } else if (e instanceof NoCredentialException) {
            callback.onError("No Google account on this phone. Add one in Settings > Accounts, then try again.");
        } else {
            Log.w(TAG, "Google sign-in failed: " + e.getClass().getSimpleName());
            callback.onError("Google sign-in failed. Please try again.");
        }
    }
}
