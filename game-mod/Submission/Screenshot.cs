using System;
using System.Collections;
using System.IO;
using MelonLoader;
using UnityEngine;

namespace CombustorChallenges
{
    /// <summary>
    /// Full-screen capture with a downscale loop so the PNG stays under the
    /// backend limit.  Uses the same Unity APIs already proven by Probe Charts
    /// (Texture2D.ReadPixels + ImageConversion.EncodeToPNG), with
    /// ScreenCapture.CaptureScreenshot as a fallback.
    /// </summary>
    public static class Screenshot
    {
        public const int MaxBytes = 7 * 1024 * 1024;

        public static IEnumerator Capture(Action<byte[]> onDone, Action<string> onError)
        {
            yield return new WaitForEndOfFrame();

            byte[] png = null;
            string error = "";
            try
            {
                png = CaptureReadPixels();
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Log.Warn("ReadPixels capture failed: " + ex.Message);
            }

            if (png == null || png.Length == 0)
            {
                yield return CaptureFallback(bytes => png = bytes, message => error = message);
            }

            if (png != null && png.Length > 0)
            {
                onDone?.Invoke(png);
            }
            else
            {
                onError?.Invoke(string.IsNullOrEmpty(error) ? "screenshot failed" : error);
            }
        }

        private static byte[] CaptureReadPixels()
        {
            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0)
            {
                throw new InvalidOperationException("screen has no size");
            }

            Texture2D current = new Texture2D(width, height, TextureFormat.RGB24, false);
            current.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            current.Apply(false);

            try
            {
                int guard = 0;
                while (guard < 4)
                {
                    byte[] encoded = Encode(current);
                    if (encoded.Length <= MaxBytes || width <= 960)
                    {
                        return encoded;
                    }
                    int nextWidth = Math.Max(960, width / 2);
                    int nextHeight = Math.Max(540, height / 2);
                    Texture2D smaller = Downscale(current, nextWidth, nextHeight);
                    UnityEngine.Object.Destroy(current);
                    current = smaller;
                    width = nextWidth;
                    height = nextHeight;
                    guard++;
                }
                return Encode(current);
            }
            finally
            {
                if (current != null)
                {
                    UnityEngine.Object.Destroy(current);
                }
            }
        }

        private static Texture2D Downscale(Texture2D source, int width, int height)
        {
            RenderTexture temporary = RenderTexture.GetTemporary(width, height, 0);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, temporary);
                RenderTexture.active = temporary;
                var result = new Texture2D(width, height, TextureFormat.RGB24, false);
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                result.Apply(false);
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
            }
        }

        private static byte[] Encode(Texture2D texture)
        {
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte> raw =
                ImageConversion.EncodeToPNG(texture);
            if (raw == null)
            {
                return Array.Empty<byte>();
            }
            var bytes = new byte[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                bytes[i] = raw[i];
            }
            return bytes;
        }

        private static IEnumerator CaptureFallback(Action<byte[]> onDone, Action<string> onError)
        {
            string directory = Path.Combine(
                MelonLoader.Utils.MelonEnvironment.GameRootDirectory,
                "UserData",
                "CombustorChallenges",
                "captures");
            string path = Path.Combine(directory, "submission.png");
            string failure = "";
            try
            {
                Directory.CreateDirectory(directory);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (Exception ex)
            {
                failure = ex.Message;
            }

            if (!string.IsNullOrEmpty(failure))
            {
                onError?.Invoke(failure);
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && !File.Exists(path))
            {
                yield return null;
            }

            byte[] bytes = null;
            if (File.Exists(path))
            {
                try
                {
                    bytes = File.ReadAllBytes(path);
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                }
            }
            if (bytes != null && bytes.Length > 0)
            {
                onDone?.Invoke(bytes);
            }
            else
            {
                onError?.Invoke(string.IsNullOrEmpty(failure)
                    ? "ScreenCapture produced no file"
                    : failure);
            }
        }
    }
}
