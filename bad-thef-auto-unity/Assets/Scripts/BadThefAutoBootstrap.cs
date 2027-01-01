using UnityEngine;

namespace BadThefAuto
{
    public static class BadThefAutoBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartGame()
        {
            if (Object.FindFirstObjectByType<GameWorld>() != null) return;
            var root = new GameObject("Bad Theft Auto - North Yankton Prologue");
            root.AddComponent<GameWorld>();
        }
    }
}
