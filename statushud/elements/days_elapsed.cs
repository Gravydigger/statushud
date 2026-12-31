using System;
using Vintagestory.API.Client;

namespace StatusHud;

public class StatusHudDaysElapsedElement : StatusHudElement
{
    public const string Name = "days_elapsed";
    private const string textKey = "shud-days_elapsed";

    protected readonly StatusHudDaysElapsedRenderer elapsedRenderer;

    // ReSharper disable once MemberCanBeProtected.Global
    public StatusHudDaysElapsedElement(StatusHudSystem system) : base(system)
    {
        elapsedRenderer = new StatusHudDaysElapsedRenderer(system, this);
        this.system.capi.Event.RegisterRenderer(elapsedRenderer, EnumRenderStage.Ortho);
    }

    public override string ElementName => Name;

    public override StatusHudRenderer GetRenderer()
    {
        return elapsedRenderer;
    }

    public virtual string GetTextKey()
    {
        return textKey;
    }

    public override void Tick()
    {
        // Most players expect the day to increment at midnight, and not the time when the world was created (8AM).
        const double offset = 0.667;

        int daysElapsed = (int)Math.Ceiling(system.capi.World.Calendar.ElapsedDays - offset);

        elapsedRenderer.SetText(daysElapsed.ToString());
    }

    public override void Dispose()
    {
        elapsedRenderer.Dispose();
        system.capi.Event.UnregisterRenderer(elapsedRenderer, EnumRenderStage.Ortho);
    }
}

public class StatusHudDaysElapsedRenderer : StatusHudRenderer
{
    public StatusHudDaysElapsedRenderer(StatusHudSystem system, StatusHudDaysElapsedElement elapsedElement) : base(system)
    {
        text = new StatusHudText(this.system.capi, elapsedElement.GetTextKey(), system.Config);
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
        system.capi.Render.RenderTexture(system.textures.TexturesDict["calendar"].TextureId, x, y, w, h);
    }

    public override void Dispose()
    {
        base.Dispose();
        text.Dispose();
    }
}