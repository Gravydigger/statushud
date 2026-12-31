using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;

namespace StatusHud;

public class StatusHudPitchElement : StatusHudElement
{
    public const string Name = "pitch";
    private readonly StatusHudPitchRenderer renderer;

    public StatusHudPitchElement(StatusHudSystem system) : base(system)
    {
        renderer = new StatusHudPitchRenderer(this.system, this);
        this.system.capi.Event.RegisterRenderer(renderer, EnumRenderStage.Ortho);
    }

    public override string ElementName => Name;

    public override StatusHudRenderer GetRenderer()
    {
        return renderer;
    }

    public override void Tick()
    {
        // Refer to Renderer for details.
    }

    public override void Dispose()
    {
        renderer.Dispose();
        system.capi.Event.UnregisterRenderer(renderer, EnumRenderStage.Ortho);
    }
}

public class StatusHudPitchRenderer : StatusHudRenderer
{
    private const string textKey = "shud-pitch";
    private readonly StatusHudPitchElement element;

    public StatusHudPitchRenderer(StatusHudSystem system, StatusHudPitchElement element) : base(system)
    {
        this.element = element;
        text = new StatusHudText(this.system.capi, textKey, system.Config);
    }

    public override void Reload()
    {
        text.ReloadText(pos);
    }

    protected override void Update()
    {
        base.Update();
        text.SetPos(pos);
    }

    protected override void Render()
    {
        float pitch = -system.capi.World.Player.CameraPitch;

        int pitchText = (int)Math.Round(pitch * GameMath.RAD2DEG) + 180;
        text.SetText(pitchText + "°");

        system.capi.Render.RenderTexture(system.textures.TexturesDict["pitch"].TextureId, x, y, w, h);

        IShaderProgram prog = system.capi.Render.GetEngineShader(EnumShaderProgram.Gui);
        prog.Uniform("rgbaIn", ColorUtil.WhiteArgbVec);
        prog.Uniform("extraGlow", 0);
        prog.Uniform("applyColor", 0);
        prog.Uniform("noTexture", 0f);
        prog.BindTexture2D("tex2d", system.textures.TexturesDict["rotate_needle"].TextureId, 0);

        const float centreMatrix = 0.5f;
        const float needleOffset = 0.3f;

        // Use hidden matrix and mesh because this element is never hidden.
        hiddenMatrix.Set(system.capi.Render.CurrentModelviewMatrix)
            .Translate(x + w * (centreMatrix + needleOffset), y + h * centreMatrix, 50)
            .Scale(w, h, 0)
            .Scale(0.5f, 0.5f, 0)
            .RotateZ(pitch);

        prog.UniformMatrix("projectionMatrix", system.capi.Render.CurrentProjectionMatrix);
        prog.UniformMatrix("modelViewMatrix", hiddenMatrix.Values);

        system.capi.Render.RenderMesh(hiddenMesh);
    }

    private static int Modulo(int n, int m)
    {
        return (n % m + m) % m;
    }

    public override void Dispose()
    {
        base.Dispose();
        text.Dispose();
    }
}