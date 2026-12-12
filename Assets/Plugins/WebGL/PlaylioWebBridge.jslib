// Browser side of the WebGL build: Google sign-in button and "Open payment page" link.
// Both are real HTML elements above the Unity canvas, so the browser sees a real click and does not
// block the pop-up / new tab. C# polls the state: 0 = waiting, 1 = done, 2 = cancelled, 3 = failed.
// Tokens are never logged.
var PlaylioWebBridge = {
  $PlaylioWeb: {
    overlay: null,
    googleState: 0,
    googleToken: "",
    googleRun: 0,
    payState: 0,

    closeOverlay: function () {
      if (PlaylioWeb.overlay && PlaylioWeb.overlay.parentNode)
        PlaylioWeb.overlay.parentNode.removeChild(PlaylioWeb.overlay);
      PlaylioWeb.overlay = null;
    },

    // Returns the box that holds the content; Cancel runs onCancel after the overlay is gone.
    openOverlay: function (title, text, onCancel) {
      PlaylioWeb.closeOverlay();
      if (document.fullscreenElement && document.exitFullscreen)
        document.exitFullscreen();

      var shade = document.createElement("div");
      shade.style.cssText = "position:fixed;left:0;top:0;right:0;bottom:0;z-index:2147483000;display:flex;" +
        "align-items:center;justify-content:center;background:rgba(7,4,20,0.82);font-family:Arial,sans-serif;";
      var box = document.createElement("div");
      box.style.cssText = "width:300px;max-width:88vw;padding:26px 20px;box-sizing:border-box;text-align:center;" +
        "border-radius:22px;border:2px solid #22d3ee;background:#140a2a;color:#ffffff;box-shadow:0 0 28px #7c3aed;";

      var heading = document.createElement("div");
      heading.textContent = title;
      heading.style.cssText = "font-size:21px;font-weight:bold;margin-bottom:8px;";
      var message = document.createElement("div");
      message.textContent = text;
      message.style.cssText = "font-size:14px;line-height:1.4;color:#b7c1d6;margin-bottom:18px;";
      var content = document.createElement("div");
      content.style.cssText = "min-height:46px;display:flex;align-items:center;justify-content:center;";
      var cancel = document.createElement("button");
      cancel.type = "button";
      cancel.textContent = "Cancel";
      cancel.style.cssText = "margin-top:16px;padding:11px 28px;font-size:15px;color:#b7c1d6;background:transparent;" +
        "border:1px solid #4b5675;border-radius:22px;cursor:pointer;";
      cancel.onclick = function () {
        PlaylioWeb.closeOverlay();
        onCancel();
      };

      box.appendChild(heading);
      box.appendChild(message);
      box.appendChild(content);
      box.appendChild(cancel);
      shade.appendChild(box);
      document.body.appendChild(shade);
      PlaylioWeb.overlay = shade;
      return content;
    },

    loadGoogle: function (ready, failed) {
      if (window.google && window.google.accounts && window.google.accounts.id) {
        ready();
        return;
      }
      var script = document.createElement("script");
      script.src = "https://accounts.google.com/gsi/client";
      script.async = true;
      script.onload = ready;
      script.onerror = function () {
        if (script.parentNode)
          script.parentNode.removeChild(script);
        failed();
      };
      document.head.appendChild(script);
    }
  },

  PlaylioWeb_GoogleStart: function (clientIdPtr) {
    var clientId = UTF8ToString(clientIdPtr);
    var run = ++PlaylioWeb.googleRun;
    PlaylioWeb.googleState = 0;
    PlaylioWeb.googleToken = "";

    // A late answer from an attempt that was cancelled or replaced is ignored.
    var finish = function (state, token) {
      if (run !== PlaylioWeb.googleRun || PlaylioWeb.googleState !== 0)
        return;
      PlaylioWeb.googleToken = token;
      PlaylioWeb.googleState = state;
      PlaylioWeb.closeOverlay();
    };

    var content = PlaylioWeb.openOverlay("Sign in with Google", "Use the button below to choose your Google account.",
      function () { finish(2, ""); });

    PlaylioWeb.loadGoogle(function () {
      if (run !== PlaylioWeb.googleRun || PlaylioWeb.googleState !== 0)
        return;
      try {
        window.google.accounts.id.initialize({
          client_id: clientId,
          auto_select: false,
          callback: function (reply) {
            if (reply && reply.credential)
              finish(1, reply.credential);
            else
              finish(3, "");
          }
        });
        window.google.accounts.id.renderButton(content, {
          type: "standard", theme: "filled_black", size: "large", shape: "pill", text: "continue_with", width: 250
        });
      } catch (e) {
        finish(3, "");
      }
    }, function () { finish(3, ""); });
  },

  PlaylioWeb_GoogleState: function () {
    return PlaylioWeb.googleState;
  },

  // Returns the token once and forgets it.
  PlaylioWeb_GoogleTakeToken: function () {
    var token = PlaylioWeb.googleToken || "";
    PlaylioWeb.googleToken = "";
    var size = lengthBytesUTF8(token) + 1;
    var buffer = _malloc(size);
    stringToUTF8(token, buffer, size);
    return buffer;
  },

  PlaylioWeb_GoogleCancel: function () {
    PlaylioWeb.googleRun++;
    PlaylioWeb.googleToken = "";
    PlaylioWeb.closeOverlay();
  },

  PlaylioWeb_PaymentStart: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    PlaylioWeb.payState = 0;
    if (!/^https:\/\//i.test(url)) {
      PlaylioWeb.payState = 3;
      return;
    }
    var content = PlaylioWeb.openOverlay("Your payment page is ready",
      "It opens in a new tab. Come back to the game when you have paid.",
      function () { PlaylioWeb.payState = 2; });
    var link = document.createElement("a");
    link.href = url;
    link.target = "_blank";
    link.rel = "noopener";
    link.textContent = "Open payment page";
    link.style.cssText = "display:inline-block;padding:13px 24px;font-size:16px;font-weight:bold;color:#140a2a;" +
      "text-decoration:none;border-radius:24px;background:linear-gradient(90deg,#a3e635,#22d3ee);";
    link.onclick = function () {
      PlaylioWeb.payState = 1;
      // Let the browser follow the link before it is removed.
      setTimeout(PlaylioWeb.closeOverlay, 0);
    };
    content.appendChild(link);
  },

  PlaylioWeb_PaymentState: function () {
    return PlaylioWeb.payState;
  }
};

autoAddDeps(PlaylioWebBridge, "$PlaylioWeb");
mergeInto(LibraryManager.library, PlaylioWebBridge);
