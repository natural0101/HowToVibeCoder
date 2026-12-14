using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    // Runtime-only meshes and instance finishes live no longer than their room.
    internal sealed class ProfileResources : MonoBehaviour
    {
        private readonly List<Object> owned = new();
        public T Own<T>(T resource) where T : Object
        {
            owned.Add(resource);
            return resource;
        }

        private void OnDestroy()
        {
            foreach (var item in owned)
                if (item) Destroy(item);
        }
    }
}
