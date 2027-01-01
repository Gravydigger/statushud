using System;
using System.Globalization;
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

        if (inventory == null) return;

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
        }

        renderer.SetText(ToPercent(curDurability[0], maxDurability[0]),
            ToPercent(curDurability[1], maxDurability[1]),
            ToPercent(curDurability[2], maxDurability[2]));
    }

    private static string ToPercent(int num, int dem)
    {
        if (num <= 0 || dem <= 0) return "";
        string value = Math.Round(num / (float)dem*100).ToString(CultureInfo.InvariantCulture);
        return $"{value}%";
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
    private const float helmYTextOffset = 0.75f;
    private readonly StatusHudText chestplateText;
    private readonly StatusHudArmourElement element;
    private readonly StatusHudText helmetText;
    private readonly StatusHudText leggingsText;
    private bool UpdatedOnce;
    private double helmXOffset;
    private double helmYOffset;
    private double legsXOffset;
    private double legsYOffset;

    public StatusHudArmourRenderer(StatusHudSystem system, StatusHudArmourElement element) : base(system)
    {
        this.element = element;
        helmetText = new StatusHudText(this.system.capi, textKey + "-helmet", system.Config);
        chestplateText = new StatusHudText(this.system.capi, textKey + "-chest", system.Config);
        leggingsText = new StatusHudText(this.system.capi, textKey + "-leggings", system.Config);
    }

    public override void Reload()
    {
        if (pos.textAlign is StatusHudPos.TextAlign.Left or StatusHudPos.TextAlign.Right)
        {
            helmetText.ReloadText(AddPosOffset(pos, 0, (int)(helmYOffset * helmYTextOffset)));
            leggingsText.ReloadText(AddPosOffset(pos, 0, (int)legsYOffset));
        }
        else
        {
            helmetText.ReloadText(AddPosOffset(pos, (int)helmXOffset, 0));
            leggingsText.ReloadText(AddPosOffset(pos, (int)legsXOffset, 0));
        }

        chestplateText.ReloadText(pos);
    }

    public void SetText(string allText)
    {
        SetText(allText, allText, allText);
    }

    public void SetText(string helmText, string chestText, string legsText)
    {
        helmetText.SetText(helmText);
        chestplateText.SetText(chestText);
        leggingsText.SetText(legsText);
    }

    protected override void Update()
    {
        base.Update();

        double iconSize = GuiElement.scaled(StatusHudSystem.IconSize * system.Config.elementScale);
        helmXOffset = -iconSize;
        helmYOffset = -(iconSize / 1.75);
        legsXOffset = iconSize;
        legsYOffset = iconSize / 2.25;

        if (pos.textAlign is StatusHudPos.TextAlign.Left or StatusHudPos.TextAlign.Right)
        {
            helmetText.SetPos(AddPosOffset(pos, 0, (int)(helmYOffset * helmYTextOffset)));
            leggingsText.SetPos(AddPosOffset(pos, 0, (int)legsYOffset));
        }
        else
        {
            helmetText.SetPos(AddPosOffset(pos, (int)helmXOffset, 0));
            leggingsText.SetPos(AddPosOffset(pos, (int)legsXOffset, 0));
        }

        chestplateText.SetPos(pos);
    }

    private static StatusHudPos AddPosOffset(StatusHudPos originalPos, int xOffset, int yOffset)
    {
        StatusHudPos updatedPos = originalPos.DeepCopy();

        updatedPos.x += xOffset;
        updatedPos.y += yOffset;

        return updatedPos;
    }

    protected override void Render()
    {
        if (!UpdatedOnce)
        {
            UpdatedOnce = true;
            Update();
        }

        // Just show the basic armour if nothing is active, or everything is broken.
        if (element.curDurability[0] + element.curDurability[1] + element.curDurability[2] <= 0)
        {
            if (showHidden)
            {
                RenderHidden(system.textures.TexturesDict["armour"].TextureId);
            }
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            string armourPiece;
            double yOffset;
            double xOffset;

            switch (i)
            {
                case 0:
                    armourPiece = "helmet";
                    yOffset = helmYOffset;
                    xOffset = helmXOffset;
                    break;
                case 1:
                    armourPiece = "chestplate";
                    yOffset = 0;
                    xOffset = 0;
                    break;
                case 2:
                    armourPiece = "leggings";
                    yOffset = legsYOffset;
                    xOffset = legsXOffset;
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

                if (pos.textAlign is StatusHudPos.TextAlign.Left or StatusHudPos.TextAlign.Right)
                {
                    system.capi.Render.RenderTexture(
                        system.textures.TexturesDict[$"armour_{conditionStr}_{armourPiece}"].TextureId,
                        x, y + yOffset, w, h);
                }
                else
                {
                    system.capi.Render.RenderTexture(
                        system.textures.TexturesDict[$"armour_{conditionStr}_{armourPiece}"].TextureId,
                        x + xOffset, y, w, h);
                }
            }
            else
            {
                if (!showHidden) continue;

                if (pos.textAlign is StatusHudPos.TextAlign.Left or StatusHudPos.TextAlign.Right)
                {
                    RenderHidden(system.textures.TexturesDict[$"armour_good_{armourPiece}"].TextureId,
                        0, yOffset);
                }
                else
                {
                    RenderHidden(system.textures.TexturesDict[$"armour_good_{armourPiece}"].TextureId,
                        xOffset);
                }
            }
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        helmetText.Dispose();
        chestplateText.Dispose();
        leggingsText.Dispose();
        GC.SuppressFinalize(this);
    }
}