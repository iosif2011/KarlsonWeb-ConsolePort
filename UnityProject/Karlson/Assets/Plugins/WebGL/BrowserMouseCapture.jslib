mergeInto(LibraryManager.library, {
  $BrowserMouseCaptureState: { wanted: false, installed: false, hint: null },
  BrowserMouseSetCapture__deps: ['$BrowserMouseCaptureState'],
  BrowserMouseSetCapture: function (enabled) {
    var state = BrowserMouseCaptureState;
    var canvas = Module['canvas'];
    if (!canvas) return;
    if (!state.installed) {
      state.installed = true;
      var hint = document.createElement('div');
      hint.textContent = 'Click the game to capture the mouse. Press Esc to release.';
      hint.style.cssText = 'position:fixed;bottom:18px;left:50%;transform:translateX(-50%);z-index:9999;background:#222;color:white;padding:8px 14px;border-radius:4px;font:14px sans-serif;pointer-events:none;display:none';
      document.body.appendChild(hint);
      state.hint = hint;
      canvas.addEventListener('click', function (event) {
        if (!state.wanted || document.pointerLockElement === canvas) return;
        var request = canvas.requestPointerLock || canvas.webkitRequestPointerLock;
        if (!request) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        try {
          var result = request.call(canvas);
          if (result && result.catch) result.catch(function () { if (state.captureFailed) state.captureFailed(); });
        } catch (e) { if (state.captureFailed) state.captureFailed(); }
      }, true);
      document.addEventListener('pointerlockchange', function () {
        hint.textContent = 'Click the game to capture the mouse. Press Esc to release.';
        hint.style.display = state.wanted && document.pointerLockElement !== canvas ? 'block' : 'none';
      });
      var captureFailed = function () {
        if (!state.wanted) return;
        hint.textContent = 'Mouse capture was blocked. Open the game in a standalone browser tab.';
        hint.style.display = 'block';
      };
      document.addEventListener('pointerlockerror', captureFailed);
      state.captureFailed = captureFailed;
    }
    state.wanted = !!enabled;
    if (!state.wanted && document.pointerLockElement === canvas && document.exitPointerLock)
      document.exitPointerLock();
    state.hint.style.display = state.wanted && document.pointerLockElement !== canvas ? 'block' : 'none';
  }
});
