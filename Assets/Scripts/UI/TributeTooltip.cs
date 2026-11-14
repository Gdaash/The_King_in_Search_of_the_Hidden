using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

internal static class TributeTooltip
{
    private static TMP_SpriteAsset icons;

    internal static string Surcharge(int amount, string icon, bool russian)
    {
        string received = russian ? "За получение" : "For receiving";
        string tax = russian ? "дополнительный налог" : "additional tax";
        return $"\n\n{received} {amount}\u00a0<size=200%><sprite name=\"{icon}\"></size> – {tax} {amount}\u00a0<size=200%><sprite name=\"TributeOreIcon\"></size>.";
    }

    internal static TMP_SpriteAsset Icons(ResourceType ore)
    {
        if (icons != null) return icons;
        icons = Make(ore.resourceIcon, "TributeOreIcon");
        icons.fallbackSpriteAssets = new System.Collections.Generic.List<TMP_SpriteAsset>
        {
            Make(ResourceCatalog.Find("Human").resourceIcon, "TributeAidPeopleIcon"),
            Make(ResourceCatalog.Find("Cart").resourceIcon, "TributeAidCartIcon")
        };
        return icons;
    }

    private static TMP_SpriteAsset Make(Sprite sprite, string name)
    {
        var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        asset.spriteSheet = sprite.texture;
        asset.material = new Material(Shader.Find("TextMeshPro/Sprite"));
        asset.material.mainTexture = sprite.texture;
        asset.spriteInfoList = new System.Collections.Generic.List<TMP_Sprite>();
        asset.UpdateLookupTables();
        var r = sprite.rect;
        var glyph = new TMP_SpriteGlyph(0, new GlyphMetrics(r.width, r.height, 0, r.height * .8f, r.width),
            new GlyphRect((int)r.x, (int)r.y, (int)r.width, (int)r.height), 1, 0);
        asset.spriteGlyphTable.Add(glyph);
        asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xfffe, glyph) { name = name });
        asset.UpdateLookupTables();
        return asset;
    }
}
