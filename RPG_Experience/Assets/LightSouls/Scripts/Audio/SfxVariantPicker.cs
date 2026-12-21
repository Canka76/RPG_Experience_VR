using UnityEngine;

namespace LightSouls.Audio
{
    /// <summary>Picks which clip variant of a cue plays, never the same one twice in a row.</summary>
    public static class SfxVariantPicker
    {
        /// <summary>
        /// Returns an index in [0, <paramref name="count"/>), or -1 when there are no clips.
        /// <paramref name="previous"/> is the last index played (-1 for none); <paramref name="random01"/> is in [0, 1].
        /// </summary>
        public static int Pick(int count, int previous, float random01)
        {
            if (count <= 0)
                return -1;
            if (count == 1)
                return 0;

            bool skipPrevious = previous >= 0 && previous < count;
            int choices = skipPrevious ? count - 1 : count;
            int index = Mathf.Min(Mathf.FloorToInt(Mathf.Clamp01(random01) * choices), choices - 1);
            if (skipPrevious && index >= previous)
                index++;
            return index;
        }
    }
}
