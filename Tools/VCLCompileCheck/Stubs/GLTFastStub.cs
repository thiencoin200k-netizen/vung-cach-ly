using System.Threading.Tasks;
using UnityEngine;

namespace GLTFast
{
    public class GltfImport
    {
        public Task<bool> Load(string url) => Task.FromResult(false);
        public Task<bool> InstantiateMainSceneAsync(Transform parent) => Task.FromResult(false);
        public void Dispose() { }
    }
}
