using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace StatusHud;

public class StatusHudModStubElement : StatusHudElement
{
    public readonly string ModOrigin;
    public readonly string Name;
    private readonly ICoreClientAPI capi;
    private readonly string optionVal;

    private readonly StatusHudModStubRenderer renderer;
    public string ElementIcon = "unknown_element";

    public StatusHudModStubElement(StatusHudSystem system, string elementName, string eventName, string modName,
        string[] optionArray = null, int optionIndex = 0) :
        base(system)
    {
        Name = elementName;
        ModOrigin = modName;
        capi = system.capi;
        capi.Event.RegisterEventBusListener(HandleListener, filterByEventName: eventName);

        if (optionArray != null)
        {
            ElementOptionArray = optionArray;
            if (optionArray.Length < 2)
            {
                capi.Logger.Warning(StatusHudSystem.PrintModName(
                    $"Provided option list for {ModOrigin}.{Name} has less than 2 values, which is redundant."));
                ElementOptionArray = null;
                return;
            }

            if (optionIndex < 0 || optionIndex > optionArray.Length - 1)
            {
                capi.Logger.Warning(
                    StatusHudSystem.PrintModName($"Provided option index for {ModOrigin}.{Name} is invalid. " +
                                                 $"Index was {optionIndex}, option array length is {optionArray.Length}"));
                return;
            }

            optionVal = optionArray[optionIndex];
        }

        renderer = new StatusHudModStubRenderer(this.system, this);
        this.system.capi.Event.RegisterRenderer(renderer, EnumRenderStage.Ortho);
    }

    public override string ElementName => Name;

    public sealed override string[] ElementOptionArray { get; }

    public override string ElementOption => optionVal;

    public override StatusHudRenderer GetRenderer()
    {
        return renderer;
    }

    public override void ConfigOptions(string value)
    {
        // Return if options are not properly defined.
        if (ElementOptionArray == null || ElementOptionArray.Length < 2 || optionVal == "") return;

        int index = Array.FindIndex(ElementOptionArray, opt => opt == value);
        capi.Event.PushEvent($"shud_{ModOrigin}.{Name}_callback", new IntAttribute(index));

        capi.Logger.VerboseDebug(
            StatusHudSystem.PrintModName($"Send event \"shud_{ModOrigin}.{Name}_callback\" with index {index}"));
    }

    private void HandleListener(string eventName, ref EnumHandling handling, IAttribute data)
    {
        capi.Logger.VerboseDebug(
            StatusHudSystem.PrintModName($"Element {ModOrigin}.{Name} got event message from {eventName}"));

        if (data is not TreeAttribute tree) return;

        renderer.SetText(tree.GetAsString("text", ""));
        ElementIcon = tree.GetAsString("icon", "unknown_element");
    }

    // Offload the calculating of the text to the calling mod.
    public override void Tick()
    {
    }

    public override void Dispose()
    {
        renderer.Dispose();
        system.capi.Event.UnregisterRenderer(renderer, EnumRenderStage.Ortho);
        system.capi.Event.UnregisterEventBusListener(HandleListener);
    }

    public class StatusHudModStubRenderer : StatusHudRenderer
    {
        private readonly StatusHudModStubElement element;
        public StatusHudModStubRenderer(StatusHudSystem system, StatusHudModStubElement element) : base(system)
        {
            this.element = element;
            string textKey = $"shud-{element.Name}";

            text = new StatusHudText(this.system.capi, textKey, system.Config);
        }

        public override void Reload()
        {
            text.ReloadText(pos);
        }

        public void SetText(string value)
        {
            text.Set(value);
        }

        protected override void Update()
        {
            base.Update();
            text.SetPos(pos);
        }

        protected override void Render()
        {
            system.capi.Render.RenderTexture(system.textures.TexturesDict[element.ElementIcon].TextureId, x, y, w, h);
        }

        public override void Dispose()
        {
            base.Dispose();
            text.Dispose();
        }
    }
}