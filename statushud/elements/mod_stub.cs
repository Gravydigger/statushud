using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace StatusHud;

public class StatusHudModStubElement : StatusHudElement
{
    public readonly string ModOrigin;
    public readonly string Name;
    private readonly ICoreClientAPI capi;
    private readonly string optionVal;
    private readonly bool probeElement;

    private readonly StatusHudModStubRenderer renderer;

    public string ElementIcon = "unknown_element";

    public StatusHudModStubElement(StatusHudSystem system, string elementName, string eventName, string modName,
        string[] optionArray = null, int optionIndex = 0, bool probe = false) :
        base(system)
    {
        Name = elementName;
        ModOrigin = modName;
        capi = system.capi;

        probeElement = probe;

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

        // We might not want to create a full element, like in configgui.cs.
        // In this case, return before making other unneeded items. 
        if (probe) return;

        renderer = new StatusHudModStubRenderer(this.system, this, eventName);
        capi.Event.RegisterEventBusListener(HandleListener, filterByEventName: eventName);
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
        if (probeElement) return;

        renderer.Dispose();
        system.capi.Event.UnregisterRenderer(renderer, EnumRenderStage.Ortho);
        system.capi.Event.UnregisterEventBusListener(HandleListener);
    }

    public class StatusHudModStubRenderer : StatusHudRenderer
    {
        private readonly StatusHudModStubElement element;

        private bool isActive = true;
        private float[] oldColourArray;
        public StatusHudModStubRenderer(StatusHudSystem system, StatusHudModStubElement element, string eventName) :
            base(system)
        {
            this.element = element;
            string textKey = $"shud-{element.Name}";

            text = new StatusHudText(this.system.capi, textKey, system.Config);

            system.capi.Event.RegisterEventBusListener(HandleListener, filterByEventName: eventName);
        }

        public override void Reload()
        {
            text.ReloadText(pos);
        }

        public void SetText(string value)
        {
            text.SetText(value);
        }

        public void SetFontColour(Vec4f colour)
        {
            text.SetFontColour(colour);
            Reload();
        }

        protected override void Update()
        {
            base.Update();
            text.SetPos(pos);
        }

        private void HandleListener(string eventName, ref EnumHandling handling, IAttribute data)
        {
            system.capi.Logger.VerboseDebug(
                StatusHudSystem.PrintModName(
                    $"Renderer {element.ModOrigin}.{element.Name} got event message from {eventName}"));

            if (data is not TreeAttribute tree) return;

            // Get if Active.
            isActive = tree.GetBool("active", true);

            // Get text colour.
            float[] colourArray = (tree["color"] as FloatArrayAttribute)?.value;
            if (colourArray == null || colourArray == oldColourArray) return;

            oldColourArray = colourArray;

            Vec4f colour = colourArray.Length switch
            {
                3 => new Vec4f(colourArray[0], colourArray[1], colourArray[2], 1),
                4 => new Vec4f(colourArray[0], colourArray[1], colourArray[2], colourArray[3]),
                _ => null
            };

            if (colour == null) return;

            SetFontColour(colour);
        }

        protected override void Render()
        {
            if (!isActive)
            {
                if (showHidden)
                {
                    RenderHidden(system.textures.TexturesDict[element.ElementIcon].TextureId);
                }
                return;
            }

            system.capi.Render.RenderTexture(system.textures.TexturesDict[element.ElementIcon].TextureId, x, y, w, h);
        }

        public override void Dispose()
        {
            base.Dispose();
            text.Dispose();
        }
    }
}