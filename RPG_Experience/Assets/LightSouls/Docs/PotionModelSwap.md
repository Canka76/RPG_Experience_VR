# K5.4 – Swapping in the real potion bottle model

The potion prefabs are model-agnostic. All logic lives on the prefab **root**. The look is a child named **`Visual`**.

```
HealthPotion (root)  Rigidbody, CapsuleCollider, XRGrabInteractable, GrabHaptics, RespawnWhenLost,
                     PotionBottle, PotionLiquidTint, PotionDrinkDetector, PotionConsumeFeedback, SpentPotionDespawner
├─ Visual            placeholder cylinders  ← replaced by the FBX
│  ├─ Liquid         tinted with the potion's liquid colour
│  └─ Neck
└─ Spout             bottle opening, used by the drinking check (stays on the root)
```

## Prepare the FBX (in the model's import settings)
- **Upright:** the neck must point along **+Y** once imported. The tilt check uses the root's up axis.
- **Pivot:** put the pivot at the bottom centre of the bottle. Real size is about 8 cm wide and 20 cm tall. Check the import *Scale Factor*.
- **Liquid:** name the liquid mesh so it contains **`Liquid`**, for example `Bottle_Liquid`. Give it its own material. It is tinted red or blue at runtime.
- **No colliders:** turn **Generate Colliders** off. The root CapsuleCollider is the collider.

## Swap
1. Run **LightSouls → Potions → Create Potion Assets** once, if the prefabs don't exist yet.
2. In the Project window, select the FBX. Ctrl-click `HealthPotion.prefab` and/or `ManaPotion.prefab` to add them to the selection.
   - If you select only the FBX, the tool offers to update every potion prefab in `Assets/LightSouls/Prefabs/Potions`.
3. Run **LightSouls → Potions → Replace Visual With Selected Model**.

The tool:
- replaces `Visual` with the model, keeping the model's own import rotation and scale;
- points `PotionLiquidTint` at the `*Liquid*` renderer;
- sets `XRGrabInteractable → Predicted Visuals Transform`;
- refits the root CapsuleCollider to the model's bounds;
- moves `Spout` to the top centre of the model.

Check the Console for warnings, such as no liquid renderer found or colliders found in the model.

## Check afterwards
- Open the prefab. If the model is not upright, rotate the `Visual` child, not the root.
- Move `Spout` exactly onto the bottle opening if the top centre isn't the opening.
- If the liquid colour is wrong, assign **Liquid Renderer** on `PotionLiquidTint` by hand.
- Without a `*Liquid*` mesh the model's own materials are shown unchanged.
