/**
 * ZSA OS 9.4.0 — Shared WebView2 & Core Bridge Helper
 * Connects frontend HTML5 applications to the C# Core Shell.
 */
(function (global) {
  'use strict';

  // The standalone ZTV player runs the same broadcast without an OS bridge.
  if (document.documentElement.dataset.surface === 'tv' &&
      new URLSearchParams(location.search).get('player') === '1') return;

  var listeners = new Map();
  var isWebView = Boolean(global.chrome && global.chrome.webview && typeof global.chrome.webview.postMessage === 'function');

  function dispatch(type, payload) {
    var handlers = listeners.get(type);
    if (handlers && handlers.length) {
      for (var i = 0; i < handlers.length; i++) {
        try {
          handlers[i](payload);
        } catch (err) {
          console.error('[ZsaBridge] Error in listener for "' + type + '":', err);
        }
      }
    }

    var wildcard = listeners.get('*');
    if (wildcard && wildcard.length) {
      for (var j = 0; j < wildcard.length; j++) {
        try {
          wildcard[j](type, payload);
        } catch (errWild) {
          console.error('[ZsaBridge] Error in wildcard listener:', errWild);
        }
      }
    }
  }

  function handleRawMessage(eventData) {
    var data = eventData;
    if (typeof data === 'string') {
      try {
        data = JSON.parse(data);
      } catch (e) {
        // Not a JSON string
        return;
      }
    }

    if (!data || typeof data !== 'object') {
      return;
    }

    var type = data.type || (data.messageType ? data.messageType : null);
    var payload = data.payload !== undefined ? data.payload : (data.data !== undefined ? data.data : data);

    if (!type) {
      return;
    }

    // Auto-sync theme when state_update or theme_select arrives
    if (type === 'state_update' && payload && payload.activeTheme) {
      applyTheme(payload.activeTheme);
    } else if (type === 'theme_select' && payload && payload.theme) {
      applyTheme(payload.theme);
    }

    dispatch(type, payload);
  }

  // Setup message listener
  if (isWebView) {
    try {
      global.chrome.webview.addEventListener('message', function (ev) {
        handleRawMessage(ev.data);
      });
    } catch (e) {
      console.warn('[ZsaBridge] Failed to register webview message listener:', e);
    }
  }

  // Also listen on window for mock test events / iframe communication
  global.addEventListener('message', function (ev) {
    if (ev && ev.data) {
      handleRawMessage(ev.data);
    }
  });

  function send(type, payload) {
    var messageObj = {
      type: type,
      payload: payload || {}
    };

    if (isWebView) {
      try {
        global.chrome.webview.postMessage(JSON.stringify(messageObj));
      } catch (err) {
        try {
          global.chrome.webview.postMessage(messageObj);
        } catch (err2) {
          console.error('[ZsaBridge] postMessage failed:', err2);
        }
      }
    } else {
      console.log('[ZsaBridge Standalone Dev Send]', messageObj);
    }
  }

  function on(type, callback) {
    if (typeof callback !== 'function') return function () {};
    if (!listeners.has(type)) {
      listeners.set(type, []);
    }
    listeners.get(type).push(callback);

    return function unbind() {
      off(type, callback);
    };
  }

  function off(type, callback) {
    var arr = listeners.get(type);
    if (!arr) return;
    var index = arr.indexOf(callback);
    if (index !== -1) {
      arr.splice(index, 1);
    }
  }

  function playSound(name) {
    send('play_sound', { name: name });
  }

  function applyTheme(theme) {
    if (!document.body) return;
    document.body.classList.remove('theme-gold', 'theme-matrix');
    if (theme === 'gold') {
      document.body.classList.add('theme-gold');
    } else if (theme === 'matrix') {
      document.body.classList.add('theme-matrix');
    }
  }

  // Auto-request state from C# when DOM is ready
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', function () {
      send('get_state', {});
    });
  } else {
    send('get_state', {});
  }

  global.ZsaBridge = {
    send: send,
    on: on,
    off: off,
    playSound: playSound,
    applyTheme: applyTheme,
    isWebView: function () {
      return isWebView;
    }
  };
})(typeof window !== 'undefined' ? window : this);
