namespace LightSouls.Combat
{
    /// <summary>Minions – Side offsets of one wave row, centred on the spawner.</summary>
    public static class MinionFormation
    {
        public static float[] RowOffsets(int count, float spacing)
        {
            if (count <= 0)
                return new float[0];

            var offsets = new float[count];
            float centre = (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
                offsets[i] = (i - centre) * spacing;
            return offsets;
        }
    }
}
