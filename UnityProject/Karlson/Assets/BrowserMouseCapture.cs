using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public sealed class BrowserMouseCapture : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    static extern void BrowserMouseSetCapture(int enabled);

    int lastState = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        var host = new GameObject("Browser mouse capture");
        DontDestroyOnLoad(host);
        host.AddComponent<BrowserMouseCapture>();
    }

    void LateUpdate()
    {
        var player = PlayerMovement.Instance;
        var game = Game.Instance;
        int state = player != null && !player.paused && !player.IsDead()
            && game != null && game.playing && !game.done ? 1 : 0;
        if (state == lastState) return;
        lastState = state;
        BrowserMouseSetCapture(state);
    }
#endif
}
