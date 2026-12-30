using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Asynchronously captures the current screen framebuffer, scales to target max dimensions using the captured
    /// texture's real pixel dimensions (HiDPI/Retina safe), and encodes to JPEG with guaranteed resource cleanup.
    /// </summary>
    public static class ScreenshotCollector
    {
        public static async Awaitable<byte[]> CaptureScreenshotJpgAsync(
            int maxWidth = 1920,
            int maxHeight = 1080,
            int jpegQuality = 85
        )
        {
            await Awaitable.EndOfFrameAsync();

            Texture2D fullTex = ScreenCapture.CaptureScreenshotAsTexture();
            if (fullTex == null)
            {
                Debug.LogWarning("[ScreenshotCollector] Failed to capture screen texture.");
                return null;
            }

            RenderTexture rt = null;
            RenderTexture previousRt = null;
            Texture2D finalTex = null;
            bool switchedRt = false;

            try
            {
                int srcW = fullTex.width;
                int srcH = fullTex.height;
                if (srcW <= maxWidth && srcH <= maxHeight)
                    return fullTex.EncodeToJPG(jpegQuality);

                float scale = Mathf.Min((float)maxWidth / srcW, (float)maxHeight / srcH);
                int targetW = Mathf.Max(1, Mathf.RoundToInt(srcW * scale));
                int targetH = Mathf.Max(1, Mathf.RoundToInt(srcH * scale));

                rt = RenderTexture.GetTemporary(
                    targetW,
                    targetH,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Linear
                );

                previousRt = RenderTexture.active;
                RenderTexture.active = rt;
                switchedRt = true;

                Graphics.Blit(fullTex, rt);

                finalTex = new Texture2D(targetW, targetH, TextureFormat.RGB24, false, true);
                finalTex.ReadPixels(new Rect(0, 0, targetW, targetH), 0, 0);
                finalTex.Apply();

                return finalTex.EncodeToJPG(jpegQuality);
            }
            finally
            {
                if (switchedRt)
                    RenderTexture.active = previousRt;

                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);

                if (finalTex != null)
                    Object.Destroy(finalTex);

                Object.Destroy(fullTex);
            }
        }
    }
}
