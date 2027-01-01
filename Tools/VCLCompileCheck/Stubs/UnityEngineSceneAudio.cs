using UnityEngine;

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name { get; set; }
        public string path { get; set; }
        public int buildIndex { get; set; }
        public bool isLoaded { get; set; }
        public bool IsValid() => !string.IsNullOrEmpty(name);
    }

    public enum LoadSceneMode
    {
        Single,
        Additive
    }

    public static class SceneManager
    {
        public static Scene GetActiveScene() => default;
        public static void LoadScene(string sceneName, LoadSceneMode mode = LoadSceneMode.Single) { }
        public static void LoadScene(int sceneBuildIndex, LoadSceneMode mode = LoadSceneMode.Single) { }
    }
}

namespace UnityEngine.Audio
{
    public class AudioMixer : Object
    {
        public bool SetFloat(string name, float value) => true;
        public bool GetFloat(string name, out float value) { value = 0f; return true; }
        public AudioMixerGroup[] FindMatchingGroups(string subPath) => System.Array.Empty<AudioMixerGroup>();
    }

    public class AudioMixerGroup : Object
    {
        public AudioMixer audioMixer { get; }
    }
}
