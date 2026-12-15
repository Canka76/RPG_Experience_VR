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

## Default: Poly Haven chemistry-set bottle (CC0)
`Assets/ThirdParty/PolyHaven/ChemistrySet/chemistry_set_2k.fbx` is a whole lab set: 50 parts laid out on a grid, sharing one texture atlas.
`Replace Visual With Selected Model` would put the whole set into the potion, so use the dedicated menu instead.
It takes three parts:

| Part in `Visual` | FBX node | Notes |
|---|---|---|
| `Bottle` | `chemistry_set_bottle_clear_d` | 5 cm × 10 cm clear reagent bottle. Pivot at the bottom centre, neck along +Y. |
| `Stopper` | `chemistry_set_bottle_clear_d_cork` | Cork. Its top centre becomes the `Spout`. |
| `LiquidFill/Liquid` | `chemistry_set_bottle_content_d` | Its own renderer with the potion's liquid material (`HealthPotionLiquid` / `ManaPotionLiquid`), tinted by `PotionLiquidTint`. `LiquidFill` scales it 1.7× in height (fills the body to about 5.8 cm, below the 7 cm shoulder) and 0.93× in width (no z-fighting with the glass). |

The whole `Visual` is scaled uniformly to 16 cm tall, so it reads as a game potion in VR. Glass uses
`chemistry_set_Transparent_URP.mat` and the cork uses `chemistry_set_URP.mat`.
The **clear** bottle is used on purpose: red vs. blue liquid barely shows through the brown `bottle_dark_d`. That bottle has the same shape, so changing the node names in `ChemistrySetBottleFactory` is enough to switch.

Steps (in this order):
1. **LightSouls → Art → Create URP Materials From PBR Folder** with `Assets/ThirdParty/PolyHaven/ChemistrySet` selected. This creates the opaque and transparent (glass) materials.
2. If the potion prefabs don't exist yet: **LightSouls → Potions → Create Potion Assets**. New prefabs get the chemistry-set bottle automatically.
3. If they already exist: **LightSouls → Potions → Use Chemistry Set Bottle**. It replaces `Visual` in every potion prefab and keeps each prefab's liquid material. It also re-binds `PotionLiquidTint`, the predicted visuals, the CapsuleCollider and `Spout`.
4. Open a potion prefab and check the following:
   - the cork sits on the neck;
   - the liquid is inside the glass;
   - `Spout` is on the cork;
   - in Play mode, the liquid is red / blue.

Without the chemistry set FBX, Create Potion Assets falls back to the primitive cylinders.

## Using another model: prepare the FBX (in the model's import settings)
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
