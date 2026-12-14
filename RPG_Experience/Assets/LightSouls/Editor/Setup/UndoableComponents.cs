using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.1 – Adds components through <see cref="Undo"/> so every setup step can be undone with Ctrl+Z.
    /// </summary>
    public static class UndoableComponents
    {
        /// <summary>
        /// Returns the existing <typeparamref name="T"/> on <paramref name="target"/>, or adds one (undoable).
        /// Adds a line to <paramref name="report"/> only when something was added.
        /// </summary>
        public static T AddIfMissing<T>(GameObject target, SetupReport report = null) where T : Component
        {
            var existing = target.GetComponent<T>();
            if (existing != null)
                return existing;

            var added = Undo.AddComponent<T>(target);
            report?.Add($"Added {typeof(T).Name} to '{target.name}'.");
            return added;
        }
    }
}
