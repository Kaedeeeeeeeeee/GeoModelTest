using UnityEngine;

namespace Core
{
    /// <summary>
    /// Input lock for a short in-world sequence that takes over the camera while the game keeps
    /// running (the drilling shots). Unlike a modal it does not pause time or free the cursor;
    /// <see cref="GameInputState.GameplayBlocked"/> and the story playback flag both honour it.
    /// The lock belongs to one Unity object and is released by itself if that object is destroyed.
    /// </summary>
    public static class CinematicState
    {
        private static Object _owner;
        private static bool _held;

        public static bool IsPlaying => _held && _owner != null;

        /// <summary>Takes the lock; false when another sequence already holds it.</summary>
        public static bool Begin(Object owner)
        {
            if (owner == null) return false;
            if (IsPlaying) return _owner == owner;
            _owner = owner;
            _held = true;
            return true;
        }

        public static void End(Object owner)
        {
            if (_held && _owner != null && _owner != owner) return;
            _owner = null;
            _held = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            _owner = null;
            _held = false;
        }
    }
}
