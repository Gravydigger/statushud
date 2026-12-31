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

    public readonly int[] durability = [0, 0, 0];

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
                durability[i] = 0;
                continue;
            }

            IWearableStatsSupplier wearableStats =
                slot.Itemstack.Collectible.GetCollectibleInterface<IWearableStatsSupplier>();

            if (wearableStats == null || !wearableStats.IsArmorType(slot))
            {
                durability[i] = 0;
                continue;
            }

            int max = slot.Itemstack.Collectible.GetMaxDurability(slot.Itemstack);

            // For cases like the night vision mask, where the armour has no durability.
            if (max <= 0)
            {
                durability[i] = 0;
                continue;
            }

            durability[i] = slot.Itemstack.Collectible.GetRemainingDurability(slot.Itemstack);

            average += durability[i] / (float)max;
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
        int headDurability = element.durability[0];
        int chestDurability = element.durability[1];
        int legsDurability = element.durability[2];

        // Just show the basic armour if nothing is active.
        if (headDurability + chestDurability + legsDurability <= 0)
        {
            if (showHidden)
            {
                RenderHidden(system.textures.TexturesDict["armour"].TextureId);
            }
            return;
        }

        double iconSize = GuiElement.scaled(StatusHudSystem.IconSize * system.Config.elementScale);

        // Helmet.
        double helmOffset = iconSize / 1.75;
        if (headDurability > 0)
        {
            system.capi.Render.RenderTexture(system.textures.TexturesDict["armour_helm"].TextureId, x,
                y - helmOffset,
                w, h);
        }
        else
        {
            if (showHidden)
            {
                RenderHidden(system.textures.TexturesDict["armour_helm"].TextureId, yOffset: -helmOffset);
            }
        }
        //Chestplate.
        if (chestDurability > 0)
        {
            system.capi.Render.RenderTexture(system.textures.TexturesDict["armour_chestplate"].TextureId, x, y, w, h);
        }
        else
        {
            if (showHidden)
            {
                RenderHidden(system.textures.TexturesDict["armour_chestplate"].TextureId);
            }
        }
        // Leggings.
        double legsOffset = iconSize / 2.5;
        if (legsDurability > 0)
        {
            system.capi.Render.RenderTexture(system.textures.TexturesDict["armour_leggings"].TextureId, x,
                y + legsOffset, w, h);
        }
        else
        {
            if (showHidden)
            {
                RenderHidden(system.textures.TexturesDict["armour_leggings"].TextureId, yOffset: legsOffset);
            }
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        text.Dispose();
    }
}