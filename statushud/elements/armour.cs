using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace StatusHud;

public sealed class StatusHudArmourElement : StatusHudElement
{
    public const string Name = "armour";

    // Hard-coded. From index 12 to 14.
    // https://github.com/anegostudios/vssurvivalmod/blob/fc813681645e5cf2b87d095624b11f3705ba98fa/Systems/WearableStats.cs#L176-L190
    private const int armourOffset = 12;

    public readonly int[] curDurability = [0, 0, 0];
    public readonly int[] maxDurability = [0, 0, 0];

    private readonly StatusHudArmourRenderer renderer;

    public StatusHudArmourElement(StatusHudSystem system) : base(system)
    {
        renderer = new StatusHudArmourRenderer(this.system, this);
        this.system.capi.Event.RegisterRenderer(renderer, EnumRenderStage.Ortho);
    }

    public override string ElementName => Name;

    public override StatusHudRenderer GetRenderer()
    {
        return renderer;
    }

    public override void Tick()
    {
        IInventory inventory =
            system.capi.World.Player.InventoryManager.GetOwnInventory(GlobalConstants.characterInvClassName);

        if (inventory == null)
        {
            return;
        }

        int count = 0;
        float average = 0;

        for (int i = 0; i < 3; i++)
        {
            ItemSlot slot = inventory[i + armourOffset];

            if (slot == null || slot.Empty)
            {
                curDurability[i] = 0;
                maxDurability[i] = 0;
                continue;
            }

            IWearableStatsSupplier wearableStats =
                slot.Itemstack.Collectible.GetCollectibleInterface<IWearableStatsSupplier>();

            if (wearableStats == null || !wearableStats.IsArmorType(slot))
            {
                curDurability[i] = 0;
                maxDurability[i] = 0;
                continue;
            }

            int max = slot.Itemstack.Collectible.GetMaxDurability(slot.Itemstack);

            // For cases like the night vision mask, where the armour has no durability.
            if (max <= 0)
            {
                curDurability[i] = 0;
                maxDurability[i] = 0;
                continue;
            }

            curDurability[i] = slot.Itemstack.Collectible.GetRemainingDurability(slot.Itemstack);
            maxDurability[i] = max;

            average += curDurability[i] / (float)max;
            count++;
        }

        if (count == 0)
        {
            renderer.SetText("");
            return;
        }

        average /= count;

        renderer.SetText((int)Math.Round(average * 100, 0) + "%");
    }

    public override void Dispose()
    {
        renderer.Dispose();
        system.capi.Event.UnregisterRenderer(renderer, EnumRenderStage.Ortho);
    }
}

public class StatusHudArmourRenderer : StatusHudRenderer
{
    private const string textKey = "shud-armour";
    private readonly StatusHudArmourElement element;

    public StatusHudArmourRenderer(StatusHudSystem system, StatusHudArmourElement element) : base(system)
    {
        this.element = element;
        text = new StatusHudText(this.system.capi, textKey, system.Config);
    }

    public override void Reload()
    {
        text.ReloadText(pos);
    }

    public void SetText(string value)
    {
        text.SetText(value);
    }

    protected override void Update()
    {
        base.Update();
        text.SetPos(pos);
    }

    protected override void Render()
    {
        // Just show the basic armour if nothing is active, or everything is broken.
        if (element.curDurability[0] + element.curDurability[1] + element.curDurability[2] <= 0)
        {
            if (showHidden)
            {
                RenderHidden(system.textures.TexturesDict["armour"].TextureId);
            }
            return;
        }

        double iconSize = GuiElement.scaled(StatusHudSystem.IconSize * system.Config.elementScale);

        for (int i = 0; i < 3; i++)
        {
            string armourPiece;
            double yOffset;

            switch (i)
            {
                case 0:
                    armourPiece = "helmet";
                    yOffset = -(iconSize / 1.75);
                    break;
                case 1:
                    armourPiece = "chestplate";
                    yOffset = 0;
                    break;
                case 2:
                    armourPiece = "leggings";
                    yOffset = iconSize / 2.5;
                    break;
                default:
                    throw new IndexOutOfRangeException();
            }

            int curDurability = element.curDurability[i];

            if (curDurability > 0)
            {
                float maxDurability = element.maxDurability[i];
                float condition = curDurability / maxDurability;

                string conditionStr = condition switch
                {
                    <= 0.33f => "broken",
                    <= 0.66f => "damaged",
                    _ => "good"
                };

                system.capi.Render.RenderTexture(
                    system.textures.TexturesDict[$"armour_{conditionStr}_{armourPiece}"].TextureId, x,
                    y + yOffset,
                    w, h);
            }
            else
            {
                if (showHidden)
                {
                    RenderHidden(system.textures.TexturesDict[$"armour_good_{armourPiece}"].TextureId,
                        yOffset: yOffset);
                }
            }
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        text.Dispose();
    }
}