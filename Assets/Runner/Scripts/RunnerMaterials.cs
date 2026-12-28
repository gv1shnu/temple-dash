using UnityEngine;

/// <summary>
/// The two base materials everything is tinted from. They are real assets in Resources because URP
/// only gives primitives a lit material inside the editor: in a build, a primitive's own material
/// shows up magenta. RunnerGlow also keeps the shader's emission variant in the build.
/// </summary>
public static class RunnerMaterials
{
    static Material lit, glow;

    public static Material Lit => lit != null ? lit : lit = Resources.Load<Material>("RunnerLit");
    public static Material Glow => glow != null ? glow : glow = Resources.Load<Material>("RunnerGlow");
}
