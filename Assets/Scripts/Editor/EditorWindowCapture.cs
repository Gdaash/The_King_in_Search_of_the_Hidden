#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Captures Unity's own Editor framebuffer, without other desktop windows.</summary>
public static class EditorWindowCapture
{
    public static void Save(EditorWindow window, string path)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var parent = typeof(EditorWindow).GetField("m_Parent", flags)?.GetValue(window);
        if (parent == null) throw new InvalidOperationException("Window has no rendered host");
        var gui = typeof(Editor).Assembly.GetType("UnityEditor.GUIView");
        gui.GetMethod("RepaintImmediately", flags)?.Invoke(parent, null);
        float scale = EditorGUIUtility.pixelsPerPoint;
        int width = Mathf.RoundToInt(window.position.width * scale), height = Mathf.RoundToInt(window.position.height * scale);
        var render = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        Texture2D texture = null;
        try
        {
            gui.GetMethod("GrabPixels", flags).Invoke(parent, new object[] {render, new Rect(0, 0, width, height)});
            RenderTexture.active = render;
            texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
            if (SystemInfo.graphicsUVStartsAtTop)
            {
                var pixels = texture.GetPixels32();
                for (int y = 0; y < height / 2; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int a = y * width + x, b = (height - y - 1) * width + x;
                        (pixels[a], pixels[b]) = (pixels[b], pixels[a]);
                    }
                texture.SetPixels32(pixels); texture.Apply();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(render);
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
#endif
