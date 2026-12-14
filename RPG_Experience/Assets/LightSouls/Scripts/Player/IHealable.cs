namespace LightSouls.Player
{
    /// <summary>Something whose health can be restored (e.g. by a health potion).</summary>
    public interface IHealable
    {
        /// <summary>Returns the health actually restored.</summary>
        float Heal(float amount);
    }
}
