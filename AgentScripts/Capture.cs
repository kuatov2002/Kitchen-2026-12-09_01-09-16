using UnityEngine;
public static class Capture
{
    // Render the main camera (with Cinemachine state as is) into a WxH texture and save a PNG.
    public static string Shot(int w, int h, string path)
    {
        var cam = Camera.main;
        var rt = new RenderTexture(w, h, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        float size = cam.orthographicSize;
        cam.orthographicSize = Mathf.Max(Kitchen.RoomLayout.RoomCamSize, 23.4f / ((float)w / h) * 0.5f);
        cam.Render();
        cam.orthographicSize = size;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = prev; RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        var t = Kitchen.Combat.Player;
        var sp = cam.WorldToScreenPoint(new Vector3(0, 0, 0));
        return $"tim screen height px = {h / (2f * Mathf.Max(Kitchen.RoomLayout.RoomCamSize, 23.4f / ((float)w / h) * 0.5f)) * 1.8f:0.0}";
    }
}
