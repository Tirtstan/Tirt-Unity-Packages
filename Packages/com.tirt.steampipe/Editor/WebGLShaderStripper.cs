using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tirt.SteamPipe
{
    /// <summary>Strips high-cbuffer shader variants that exceed GLES3 slot limits during WebGL builds.</summary>
    public sealed class WebGLShaderStripper : IPreprocessShaders
    {
        public int callbackOrder => 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
#if UNITY_WEBGL
            var dotsKeyword = new ShaderKeyword(shader, "DOTS_INSTANCING_ON");
            var probeL1Keyword = new ShaderKeyword(shader, "PROBE_VOLUMES_L1");
            var probeL2Keyword = new ShaderKeyword(shader, "PROBE_VOLUMES_L2");

            int stripped = 0;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet keywords = data[i].shaderKeywordSet;
                if (
                    keywords.IsEnabled(dotsKeyword)
                    || keywords.IsEnabled(probeL1Keyword)
                    || keywords.IsEnabled(probeL2Keyword)
                )
                {
                    data.RemoveAt(i);
                    stripped++;
                }
            }

            if (stripped > 0)
            {
                Debug.Log(
                    $"[WebGLShaderStripper] Stripped {stripped} variant(s) from {shader.name} ({snippet.passName})"
                );
            }
#endif
        }
    }
}
