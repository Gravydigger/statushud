using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using statushud;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Util;

namespace StatusHud;

// ReSharper disable once ClassNeverInstantiated.Global
public class StatusHudSystem : ModSystem
{
    public const string Domain = "statushudcont";
    public const int IconSize = 32;
    public const int SlowListenInterval = 1000;
    public const int FastListenInterval = 100;

    private static readonly Dictionary<string, (string, string, string, string[], int)> ModdedElementsStore = new();

    public ICoreClientAPI capi;

    private StatusHudConfigManager configManager;
    private StatusHudConfigGui dialog;

    // Key is "modDomain.elementName".
    internal Dictionary<string, StatusHudElement> elements;
    private List<StatusHudElement> fastElements;
    private long fastListenerId;
    private List<StatusHudElement> slowElements;
    private long slowListenerId;

    public static Dictionary<string, Type> ElementTypes { get; } = typeof(StatusHudElement).Assembly.GetTypes()
        .Where(t => t.IsSubclassOf(typeof(StatusHudElement)) && t != typeof(StatusHudModStubElement))
        .ToDictionary(
            t => $"{Domain}.{t.GetField("Name", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)}",
            t => t);

    public StatusHudTextures textures { get; private set; }

    public StatusHudConfig Config => configManager.Config;
    public string Uuid { get; private set; }

    // Used if other mods want to add elements to StatusHud.
    public void AddElement(string modDomain, string elementName, string eventName, string[] optionArray = null,
        int optionIndex = 0)
    {
        string elementId = $"{modDomain}.{elementName}";

        if (ElementTypes.ContainsKey(elementId))
        {
            capi.Logger.Debug(PrintModName($"Tried to add an already existing element {elementName} from {modDomain}"));
            return;
        }

        ModdedElementsStore.Add(elementId, (elementName, eventName, modDomain, optionArray, optionIndex));
        ElementTypes.Add(elementId, typeof(StatusHudModStubElement));

        capi.Logger.Debug(
            PrintModName($"Added modded element {elementName} from {modDomain}"));
    }

    public override bool ShouldLoad(EnumAppSide side)
    {
        return side == EnumAppSide.Client;
    }

    public override void StartPre(ICoreAPI api)
    {
        base.StartPre(api);
        capi = api as ICoreClientAPI;
    }

    public override void StartClientSide(ICoreClientAPI capi)
    {
        base.StartClientSide(capi);

        elements = [];
        slowElements = [];
        fastElements = [];

        configManager = new StatusHudConfigManager(this);
        textures = new StatusHudTextures(this.capi, IconSize * Config.elementScale);

        if (configManager.Config.elements.Count == 0)
        {
            InstallDefault();
            configManager.Save();
        }

        slowListenerId = this.capi.Event.RegisterGameTickListener(SlowTick, SlowListenInterval);
        fastListenerId = this.capi.Event.RegisterGameTickListener(FastTick, FastListenInterval);

        capi.Event.PlayerJoin += SetUuid;
        // Used to check for new elements for other mods
        capi.Event.IsPlayerReady += PostLoad;

        capi.Input.RegisterHotKey("statushudconfiggui", "Status Hud Menu", GlKeys.U, HotkeyType.GUIOrOtherControls);
        capi.Input.SetHotKeyHandler("statushudconfiggui", ToggleConfigGui);

        this.capi.Logger.Debug(PrintModName($"Current locale set to: {Lang.CurrentLocale}"));
    }

    public override void Dispose()
    {
        base.Dispose();

        capi.Event.UnregisterGameTickListener(slowListenerId);
        capi.Event.UnregisterGameTickListener(fastListenerId);
        foreach (StatusHudElement element in elements.Values)
        {
            element.Dispose();
        }

        textures.Dispose();
        dialog.Dispose();
        capi.Event.PlayerJoin -= SetUuid;
        capi.Event.IsPlayerReady -= PostLoad;
    }

    public static string PrintModName(string text)
    {
        return $"[Status HUD] {text}";
    }

    private void SlowTick(float dt)
    {
        slowElements.ForEach(e => e.Tick());
    }

    private void FastTick(float dt)
    {
        fastElements.ForEach(e => e.Tick());
    }

    // It is the caller's job to properly dispose of this.
    public StatusHudElement InstantiateElement(string name, bool probe = false)
    {
        if (!ElementTypes.TryGetValue(name, out Type type)) return null;

        // Create instance of the element.
        if (type == typeof(StatusHudModStubElement))
        {
            return !ModdedElementsStore.TryGetValue(name, out var store)
                ? null
                : new StatusHudModStubElement(this, store.Item1, store.Item2, store.Item3, store.Item4, store.Item5,
                    probe);
        }
        return (StatusHudElement)Activator.CreateInstance(type, this);
    }

    public StatusHudElement Set(string elementId)
    {
        StatusHudElement element = InstantiateElement(elementId);

        if (element == null) return null;

        // Remove any other element of the same name.
        foreach (var elementPair in elements.Where(elementVal =>
                     elementVal.Value.ElementName == element.ElementName))
        {
            elementPair.Value.Dispose();
            elements.Remove(elementPair.Key);
        }

        elements.Add(elementId, element);
        elements[elementId].Repos();

        (element.fast ? fastElements : slowElements).Add(element);

        return element;
    }

    public void Unset(string elementId)
    {
        if (!elements.TryGetValue(elementId, out StatusHudElement element)) return;

        (element.fast ? fastElements : slowElements).Remove(element);
        element.Dispose();
        elements.Remove(elementId);
    }

    // Will load elements from file.
    public void LoadConfig()
    {
        Clear();
        configManager.Load();
        configManager.LoadElements();
    }

    public void ReloadElements()
    {
        foreach (StatusHudElement element in elements.Values)
        {
            element.GetRenderer().Reload();
            element.GetRenderer().UpdateRender();
        }
    }

    public static void SetPos(StatusHudElement element, StatusHudPos.HorizAlign horizAlign, int x,
        StatusHudPos.VertAlign vertAlign, int y, StatusHudPos.TextAlign textAlign, int orientOffset)
    {
        element.SetPos(horizAlign, x, vertAlign, y, textAlign, orientOffset);
    }

    private void Clear()
    {
        if (elements.Count <= 0) return;

        fastElements.Clear();
        slowElements.Clear();

        foreach (StatusHudElement element in elements.Values)
        {
            element.Dispose();
        }

        elements.Clear();
    }

    private void SetUuid(IClientPlayer byPlayer)
    {
        if (Uuid == null && byPlayer != null)
        {
            Uuid = byPlayer.PlayerUID;
        }
    }

    private bool ToggleConfigGui(KeyCombination comb)
    {
        if (dialog.IsOpened()) dialog.TryClose();
        else dialog.TryOpen();

        return true;
    }

    private bool PostLoad(ref EnumHandling handled)
    {
        handled = EnumHandling.PassThrough;

        textures.LoadAllTextures();

        dialog = new StatusHudConfigGui(capi, this);

        capi.Logger.VerboseDebug(PrintModName("Currently loaded element types:"));
        ElementTypes.Foreach(e => capi.Logger.VerboseDebug($"\t{e.Value}"));

        capi.Logger.VerboseDebug(PrintModName("Textures Loaded:"));
        textures.TexturesDict.Foreach(e => capi.Logger.VerboseDebug($"\t{e.Key}"));

        configManager.LoadElements();

        return true;
    }

    public void InstallDefault()
    {
        Clear();

        int sideX = (int)Math.Round(IconSize * 0.75f);
        int sideMinimapX = sideX + 256;
        const int toolbarMidpoint = 390;
        int yOffset = (int)Math.Round(IconSize * 0.375f);
        int offset = (int)Math.Round(IconSize * Config.elementScale * 1.5f);

        SetPos(Set(NameToId(StatusHudDateElement.Name)), StatusHudPos.HorizAlign.Left, sideX,
            StatusHudPos.VertAlign.Bottom,
            yOffset, StatusHudPos.TextAlign.Up, 0);

        SetPos(Set(NameToId(StatusHudTimeElement.Name)), StatusHudPos.HorizAlign.Left, sideX + offset,
            StatusHudPos.VertAlign.Bottom, yOffset,
            StatusHudPos.TextAlign.Up, 0);

        SetPos(Set(NameToId(StatusHudWeatherElement.Name)), StatusHudPos.HorizAlign.Left, sideX + (int)(offset * 2f),
            StatusHudPos.VertAlign.Bottom, yOffset,
            StatusHudPos.TextAlign.Up,
            0);

        SetPos(Set(NameToId(StatusHudWindElement.Name)), StatusHudPos.HorizAlign.Left, sideX + (int)(offset * 3f),
            StatusHudPos.VertAlign.Bottom, yOffset,
            StatusHudPos.TextAlign.Up, 0);

        SetPos(Set(NameToId(StatusHudStabilityElement.Name)), StatusHudPos.HorizAlign.Center,
            sideX + toolbarMidpoint + offset, StatusHudPos.VertAlign.Bottom,
            yOffset,
            StatusHudPos.TextAlign.Up, 0);

        SetPos(Set(NameToId(StatusHudArmourElement.Name)), StatusHudPos.HorizAlign.Center,
            sideX + toolbarMidpoint + offset * 2,
            StatusHudPos.VertAlign.Bottom, (int)(yOffset * 1.25f),
            StatusHudPos.TextAlign.Right, 0);

        // Temporary fix for https://github.com/Gravydigger/statushud/issues/28 & https://github.com/anegostudios/VintageStory-Issues/issues/7607
        SetPos(Set(NameToId(StatusHudRoomElement.Name)), StatusHudPos.HorizAlign.Center,
            -1 * (sideX + toolbarMidpoint + offset),
            StatusHudPos.VertAlign.Bottom, yOffset, StatusHudPos.TextAlign.Up, 0);

        SetPos(Set(NameToId(StatusHudSleepElement.Name)), StatusHudPos.HorizAlign.Right, sideMinimapX + offset,
            StatusHudPos.VertAlign.Top, yOffset,
            StatusHudPos.TextAlign.Down, 0);

        SetPos(Set(NameToId(StatusHudWetElement.Name)), StatusHudPos.HorizAlign.Right, sideMinimapX,
            StatusHudPos.VertAlign.Top, yOffset, StatusHudPos.TextAlign.Down,
            0);

        SetPos(Set(NameToId(StatusHudTimeLocalElement.Name)), StatusHudPos.HorizAlign.Right, sideX,
            StatusHudPos.VertAlign.Bottom, yOffset, StatusHudPos.TextAlign.Up,
            0);
        return;

        string NameToId(string name)
        {
            return $"{Domain}.{name}";
        }
    }

    public void SaveConfig()
    {
        configManager.Save();
    }
}