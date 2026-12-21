using System;
using System.Collections;
using UnityEngine;

public partial class ArenaGame {
    const string FullscreenPreference = "KaosArena.Fullscreen";
    bool displayControls, lastFullscreen;

    void ConfigureDisplay(string[] args) {
        if (Application.isEditor || Application.isBatchMode) return;
        bool explicitMode = false;
        foreach (string arg in args) {
            if (arg.StartsWith("-arena", StringComparison.OrdinalIgnoreCase) &&
                (arg.EndsWith("Capture", StringComparison.OrdinalIgnoreCase) ||
                 arg.EndsWith("Test", StringComparison.OrdinalIgnoreCase) ||
                 arg.Equals("-arenaSmoke", StringComparison.OrdinalIgnoreCase))) return;
            if (arg.StartsWith("-screen-", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("-window-mode", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("-popupwindow", StringComparison.OrdinalIgnoreCase)) explicitMode = true;
        }
        displayControls = true;
        lastFullscreen = Screen.fullScreen;
        if (!explicitMode) SetDisplayMode(PlayerPrefs.GetInt(FullscreenPreference, 1) != 0);
    }

    static Vector2Int DisplaySize(bool fullscreen) {
        var display = Screen.mainWindowDisplayInfo;
        int width = display.width > 0 ? display.width : Screen.currentResolution.width;
        int height = display.height > 0 ? display.height : Screen.currentResolution.height;
        if (fullscreen) return new Vector2Int(width, height);
        // Fit the client, title bar and borders inside the desktop work area.
        var work = display.workArea;
        if (work.width > 0 && work.height > 0) { width = work.width; height = work.height; }
        int unit = Mathf.Max(1, Mathf.Min(80, (width - 32) / 16, (height - 64) / 9));
        return new Vector2Int(unit * 16, unit * 9);
    }

    static Vector2Int SetDisplayMode(bool fullscreen) {
        var size = DisplaySize(fullscreen);
        var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        if (Screen.fullScreenMode != mode || Screen.width != size.x || Screen.height != size.y)
            Screen.SetResolution(size.x, size.y, mode);
        return size;
    }

    void UpdateDisplay() {
        if (!displayControls) return;
        // Unity handles Alt+Enter itself. Observe the completed change, including
        // the asynchronous result of SetResolution, instead of toggling twice.
        if (lastFullscreen != Screen.fullScreen) {
            lastFullscreen = Screen.fullScreen;
            SetDisplayMode(lastFullscreen);
            PlayerPrefs.SetInt(FullscreenPreference, lastFullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }
        if (Input.GetKeyDown(KeyCode.F11)) SetDisplayMode(!Screen.fullScreen);
    }

    void DrawDisplayHeader() {
        // Preserve the authored 16:9 layout and allow the camera to fill any aspect.
        float scale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
        var origin = new Vector3((Screen.width - 1280f * scale) / 2, 0, 0);
        var axes = new Vector3(scale, scale, 1);
        GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, axes);
        GUI.color = new Color(.03f, .06f, .1f, .94f);
        GUI.DrawTexture(new Rect(-origin.x / scale, 0, Screen.width / scale, 82), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if(wordmark) GUI.DrawTexture(new Rect(27, 5, 150, 72), wordmark, ScaleMode.ScaleToFit);
        else GUI.Label(new Rect(28, 12, 480, 64), "KAOS / ARENA", titleStyle);
        bool showButton = menu || paused || state.phase != 1;
        GUI.Label(new Rect(showButton ? 741 : 935, 29, 270, 35),
                  (shownArena == SkyId ? "UÇUŞ 05" : shownArena == SnowId ? "ZİRVE 04" : shownArena == RainId ? "RIHTIM 03" : shownArena == 1 ? "SAHIL 02" : "MAHALLE 01") + "  /  PROTOTIP", bodyStyle);
        if (showButton && GUI.Button(new Rect(1015, 19, 237, 44),
            Screen.fullScreen ? "PENCEREYE GEÇ   F11" : "TAM EKRAN   F11", buttonStyle)
            && displayControls) SetDisplayMode(!Screen.fullScreen);
        origin.y = (Screen.height - 720f * scale) / 2;
        GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, axes);
    }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
    IEnumerator RunDisplayTest() {
        if (Application.isBatchMode || Application.isEditor) {
            Debug.LogError("ARENA_DISPLAY_FAIL: launch the standalone player with graphics");
            Application.Quit(1);
            yield break;
        }
        yield return null;
        int initialWidth = Screen.width, initialHeight = Screen.height;
        var initialMode = Screen.fullScreenMode;
        bool passed = true;
        foreach (bool full in new[] { true, false, true }) {
            var size = SetDisplayMode(full);
            var expected = full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            float deadline = Time.realtimeSinceStartup + 5;
            int stableFrames = 0;
            do {
                yield return null;
                bool correct = Screen.fullScreenMode == expected && Screen.width == size.x && Screen.height == size.y;
                stableFrames = correct ? stableFrames + 1 : 0;
            } while (stableFrames < 3 && Time.realtimeSinceStartup < deadline);
            Debug.Log($"ARENA_DISPLAY_STEP {Screen.fullScreenMode} {Screen.width}x{Screen.height} expected {expected} {size.x}x{size.y}");
            passed &= stableFrames >= 3;
        }
        Screen.SetResolution(initialWidth, initialHeight, initialMode);
        yield return null;
        yield return null;
        Debug.Log(passed ? "ARENA_DISPLAY_PASS" : "ARENA_DISPLAY_FAIL");
        Application.Quit(passed ? 0 : 1);
    }
#endif
}
