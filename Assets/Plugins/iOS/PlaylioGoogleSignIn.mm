// Native Google sign-in for Unity on iOS (GoogleSignIn pod, from PlaylioSignInDependencies.xml).
// Called from C# Playlio.Auth.Social.GoogleNativeTokenProvider. Returns a Google ID token whose
// audience is the WEB client ID (serverClientID = the server's GOOGLE_CLIENT_ID). Never logs tokens.
// The sign-in URL callback is handled through Unity's AppDelegateListener (no AppController subclass,
// so other plugins' controllers are not replaced).

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <GoogleSignIn/GoogleSignIn.h>
#import "UnityAppController.h"
#import "PluginBase/AppDelegateListener.h"

typedef void (*PlaylioGoogleSignInCallback)(int requestId, const char* idToken, const char* error);

@interface PlaylioGoogleSignInListener : NSObject <AppDelegateListener>
+ (instancetype)shared;
@end

@implementation PlaylioGoogleSignInListener

+ (instancetype)shared
{
    static PlaylioGoogleSignInListener* instance = nil;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        instance = [[PlaylioGoogleSignInListener alloc] init];
        UnityRegisterAppDelegateListener(instance);
    });
    return instance;
}

- (void)onOpenURL:(NSNotification*)notification
{
    NSURL* url = notification.userInfo[@"url"];
    if (url != nil)
        [GIDSignIn.sharedInstance handleURL:url];
}

@end

static NSString* PlaylioString(const char* value)
{
    return value != NULL ? [NSString stringWithUTF8String:value] : @"";
}

extern "C" void PlaylioGoogleSignIn_Start(int requestId, const char* clientId, const char* serverClientId,
                                          PlaylioGoogleSignInCallback callback)
{
    if (callback == NULL)
        return;

    NSString* client = PlaylioString(clientId);
    NSString* server = PlaylioString(serverClientId);
    if (client.length == 0 || server.length == 0)
    {
        callback(requestId, NULL, "Google sign-in is not set up yet (missing client ID).");
        return;
    }

    dispatch_async(dispatch_get_main_queue(), ^{
        [PlaylioGoogleSignInListener shared];
        GIDSignIn.sharedInstance.configuration = [[GIDConfiguration alloc] initWithClientID:client
                                                                             serverClientID:server];
        UIViewController* presenter = UnityGetGLViewController();
        [GIDSignIn.sharedInstance signInWithPresentingViewController:presenter
                                                          completion:^(GIDSignInResult* result, NSError* error) {
            if (error != nil)
            {
                if (error.code == kGIDSignInErrorCodeCanceled)
                    callback(requestId, NULL, "");
                else
                    callback(requestId, NULL, "Google sign-in failed. Please try again.");
                return;
            }

            NSString* token = result.user.idToken.tokenString;
            if (token.length == 0)
                callback(requestId, NULL, "Google did not return a sign-in token.");
            else
                callback(requestId, token.UTF8String, NULL);
        }];
    });
}
