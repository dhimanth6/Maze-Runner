using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MazeScape.AR
{
    [RequireComponent(typeof(ARAnchorManager))]
    public class ARAnchorController : MonoBehaviour
    {
        ARAnchorManager manager;
        public ARAnchor Anchor { get; private set; }
        public bool Pending { get; private set; }
        public bool ExpectsAnchor { get; private set; }
#if UNITY_EDITOR
        bool failNext;
        bool delayNext;
        [ContextMenu("Test - delay next anchor result")]
        void DelayNextResult() => delayNext = true;
        [ContextMenu("Test - fail next anchor request")]
        void FailNextRequest() => failNext = true;
#endif
        int generation;
        void Awake() => manager = GetComponent<ARAnchorManager>();

        public async Awaitable<ARAnchor> Request(Pose pose)
        {
            if (Pending || Anchor || manager.subsystem == null || !manager.subsystem.running) return null;
            #if UNITY_EDITOR
            if (failNext) { failNext = false; return null; }
#endif
            int current = generation;
            Pending = true;
            try
            {
                var result = await manager.TryAddAnchorAsync(pose);
                // A provider can return a pose before ARAnchorManager consumes its added event.
                float deadline = Time.realtimeSinceStartup + 5f;
                while (current == generation && Time.realtimeSinceStartup < deadline &&
                    result.value && result.value.pending && manager && manager.isActiveAndEnabled)
                    await Awaitable.NextFrameAsync();
                #if UNITY_EDITOR
                if (delayNext)
                {
                    delayNext = false;
                    await Awaitable.WaitForSecondsAsync(4);
                }
#endif
                if (!result.status.IsSuccess() || !result.value || result.value.pending)
                {
                    Remove(result.value);
                    return null;
                }
                if (current != generation || !this)
                {
                    Remove(result.value);
                    return null;
                }
                ExpectsAnchor = true;
                Anchor = result.value;
                return Anchor;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Anchor request failed: {error.Message}");
                return null;
            }
            finally { Pending = false; }
        }

        void Remove(ARAnchor anchor)
        {
            if (anchor && (!manager || !manager.isActiveAndEnabled || manager.subsystem == null || !manager.TryRemoveAnchor(anchor)))
                Destroy(anchor.gameObject);
        }
        public void Clear()
        {
            generation++;
            ExpectsAnchor = false;
            Remove(Anchor);
            Anchor = null;
        }
        void OnDestroy() => Clear();
    }
}
