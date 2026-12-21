using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Adds a "Hit" reaction state to the enemy animator controllers: the stone goblins (and Grukk, who uses the
    /// same controller), the forest wolves and the Alpha Wolf. EnemyAI and BossAI set the "Hit" trigger on every
    /// blow that does not kill. The controllers are patched in place, so prefabs and scenes keep their references,
    /// and running it again replaces the state instead of adding a second one.
    /// </summary>
    public static class HitReactionSetup
    {
        const string k_Menu = "LightSouls/Combat/Add Hit Reactions To Enemy Animators";
        public const string Trigger = "Hit";
        const string k_State = "Hit";

        const string k_MinionController = "Assets/_Project/Art/Minions/Animation/AC_Minion.controller";
        const string k_ArenaWolfController = "Assets/LightSouls/Prefabs/Combat/ArenaWolf.controller";
        const string k_AlphaWolfController = "Assets/LightSouls/Prefabs/Combat/AlphaWolf.controller";

        public const string GolemHitClip = "Assets/ThirdParty/Characters/StoneGolem/Animations/StoneGolem@gethit1.fbx";
        public const string WolfHitClip = "Assets/Hatogame_new/BossMonsterPack1/Wolfboss/Animation/Wolfboss@hit.FBX";

        [MenuItem(k_Menu)]
        public static void AddToAll()
        {
            int done = 0;
            done += Patch(k_MinionController, GolemHitClip, 1.5f) ? 1 : 0;
            done += Patch(k_ArenaWolfController, WolfHitClip, 1.3f) ? 1 : 0;
            done += Patch(k_AlphaWolfController, WolfHitClip, 1.3f) ? 1 : 0;
            AssetDatabase.SaveAssets();
            Debug.Log($"[Combat] Hit reaction added to {done} of 3 enemy animator controllers.");
        }

        static bool Patch(string controllerPath, string clipPath, float speed)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                Debug.LogWarning($"[Combat] Controller missing, skipped: {controllerPath}");
                return false;
            }

            return AddHitState(controller, LoadClip(clipPath), speed);
        }

        public static AnimationClip LoadClip(string path)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null)
                Debug.LogWarning($"[Combat] Hit clip missing: {path}");
            return clip;
        }

        /// <summary>
        /// Adds (or replaces) the Hit trigger and an any-state Hit state that returns to the default state. The
        /// transition is added last, so the death transition, checked earlier, always wins on the same frame.
        /// </summary>
        public static bool AddHitState(AnimatorController controller, AnimationClip clip, float speed)
        {
            if (controller == null || clip == null)
                return false;

            if (!controller.parameters.Any(p => p.name == Trigger))
                controller.AddParameter(Trigger, AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            foreach (var transition in machine.anyStateTransitions.ToArray())
                if (transition.destinationState == null || transition.destinationState.name == k_State)
                    machine.RemoveAnyStateTransition(transition);
            foreach (var child in machine.states.ToArray())
                if (child.state.name == k_State)
                    machine.RemoveState(child.state);

            var home = machine.defaultState;
            if (home == null)
                return false;

            var hit = machine.AddState(k_State, new Vector3(500f, 260f, 0f));
            hit.motion = clip;
            hit.speed = speed;

            var toHit = machine.AddAnyStateTransition(hit);
            toHit.AddCondition(AnimatorConditionMode.If, 0f, Trigger);
            toHit.canTransitionToSelf = true;   // a new blow restarts the reaction
            toHit.hasExitTime = false;
            toHit.duration = 0.05f;

            var back = hit.AddTransition(home);
            back.hasExitTime = true;
            back.exitTime = 0.85f;
            back.duration = 0.15f;

            EditorUtility.SetDirty(controller);
            return true;
        }
    }
}
