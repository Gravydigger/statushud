using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace StatusHud;

public class StatusHudModStubElement : StatusHudElement
{
    public readonly string ModOrigin;
    public readonly string Name;

    private readonly StatusHudModStubRenderer renderer;
    public string ElementIcon = "unknown_element";

    public StatusHudModStubElement(StatusHudSystem system, string elementName, string eventName, string modName) :
        base(system)
    {
        Name = elementName;
        ModOrigin = modName;
        system.capi.Event.RegisterEventBusListener(HandleListener, filterByEventName: eventName);

        renderer = new StatusHudModStubRenderer(this.system, this);
        this.system.capi.Event.RegisterRenderer(renderer, EnumRenderStage.Ortho);
    }

    public override string ElementName => Name;

    public override StatusHudRenderer GetRenderer()
    {
        return renderer;
    }

    private void HandleListener(string eventName, ref EnumHandling handling, IAttribute data)
    {
        if (data is not TreeAttribute tree) return;

        renderer.SetText(tree.GetAsString("text"));
        ElementIcon = tree.GetAsString("icon");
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