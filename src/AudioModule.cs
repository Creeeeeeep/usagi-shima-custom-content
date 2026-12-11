using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UsagiShima.CustomItems
{
    /// <summary>最小的 16-bit PCM WAV 读取器 + 一次性播放。</summary>
    internal static class AudioModule
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Load(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (Cache.TryGetValue(path, out AudioClip cached))
            {
                return cached;
            }

            AudioClip clip = null;
            try
            {
                clip = ParseWav(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));
            }
            catch (Exception e)
            {
                LogUtil.Error($"[CustomContent] 读取音效失败 {path}: {e.Message}");
            }

            Cache[path] = clip;
            return clip;
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            if (clip == null || volume <= 0.001f)
            {
                return;
            }

            try
            {
                AudioSource.PlayClipAtPoint(clip, position, Mathf.Clamp01(volume));
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 播放音效失败: " + e.Message);
            }
        }

        private static AudioClip ParseWav(byte[] bytes, string name)
        {
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F')
            {
                throw new InvalidDataException("不是 RIFF/WAV 文件");
            }

            int channels = 1;
            int sampleRate = 44100;
            int bitsPerSample = 16;
            int dataOffset = -1;
            int dataLength = 0;

            int pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                string chunkId = "" + (char)bytes[pos] + (char)bytes[pos + 1] + (char)bytes[pos + 2] + (char)bytes[pos + 3];
                int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                int body = pos + 8;

                if (chunkId == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, body + 2);
                    sampleRate = BitConverter.ToInt32(bytes, body + 4);
                    bitsPerSample = BitConverter.ToInt16(bytes, body + 14);
                }
                else if (chunkId == "data")
                {
                    dataOffset = body;
                    dataLength = Mathf.Min(chunkSize, bytes.Length - body);
                }

                pos = body + chunkSize + (chunkSize % 2);
            }

            if (dataOffset < 0 || bitsPerSample != 16)
            {
                throw new InvalidDataException($"只支持 16-bit PCM WAV（当前 {bitsPerSample}-bit）");
            }

            int sampleCount = dataLength / 2;
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = BitConverter.ToInt16(bytes, dataOffset + i * 2) / 32768f;
            }

            int perChannel = sampleCount / Mathf.Max(1, channels);
            AudioClip clip = AudioClip.Create(name, perChannel, Mathf.Max(1, channels), sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
