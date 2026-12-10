using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BpmDetector : MonoBehaviour
{
    public AudioClip audioClip;

    [ContextMenu("Analyze BPM")]
    public void Analyze()
    {
        if (audioClip == null)
        {
            Debug.LogError("Аудиоклип не назначен!");
            return;
        }

        float bpm = CalculateBPM(audioClip);
        Debug.Log($"Рассчитанный BPM для трека {audioClip.name}: {bpm:F1}");
    }

    public float CalculateBPM(AudioClip clip)
    {
        if (clip == null || clip.samples <= 0)
        {
            return 120f;
        }

        float[] energyBuffer = BuildEnergyEnvelope(clip, out int sampleRate, out int windowSize);
        List<int> peakIndices = DetectPeakIndices(energyBuffer, 43, 1.35f);

        Dictionary<int, int> intervalCounts = new Dictionary<int, int>();
        int minBpm = 60;
        int maxBpm = 180;

        float windowDuration = (float)windowSize / sampleRate;
        int minIntervalFrames = Mathf.Max(1, Mathf.RoundToInt((60f / maxBpm) / windowDuration));
        int maxIntervalFrames = Mathf.Max(minIntervalFrames + 1, Mathf.RoundToInt((60f / minBpm) / windowDuration));

        for (int i = 0; i < peakIndices.Count; i++)
        {
            for (int j = i + 1; j < peakIndices.Count; j++)
            {
                int interval = peakIndices[j] - peakIndices[i];
                if (interval >= minIntervalFrames && interval <= maxIntervalFrames)
                {
                    if (intervalCounts.ContainsKey(interval))
                    {
                        intervalCounts[interval]++;
                    }
                    else
                    {
                        intervalCounts[interval] = 1;
                    }
                }
            }
        }

        int bestInterval = 0;
        int maxCount = 0;

        foreach (var kvp in intervalCounts)
        {
            if (kvp.Value > maxCount)
            {
                maxCount = kvp.Value;
                bestInterval = kvp.Key;
            }
        }

        if (bestInterval == 0)
        {
            return 120f;
        }

        float intervalSeconds = bestInterval * windowDuration;
        float calculatedBpm = 60f / intervalSeconds;

        while (calculatedBpm < 90f)
        {
            calculatedBpm *= 2f;
        }

        while (calculatedBpm > 180f)
        {
            calculatedBpm /= 2f;
        }

        return calculatedBpm;
    }

    public List<float> DetectOnsetTimes(AudioClip clip, float sensitivity = 1.35f)
    {
        List<float> onsets = new List<float>();
        if (clip == null || clip.samples <= 0)
        {
            return onsets;
        }

        float[] energyBuffer = BuildEnergyEnvelope(clip, out int sampleRate, out int windowSize);
        List<int> peakIndices = DetectPeakIndices(energyBuffer, 43, Mathf.Clamp(sensitivity, 1.05f, 2.5f));
        float windowDuration = (float)windowSize / sampleRate;

        for (int i = 0; i < peakIndices.Count; i++)
        {
            onsets.Add(peakIndices[i] * windowDuration);
        }

        return onsets;
    }

    public float EstimateFirstBeatOffset(AudioClip clip, float bpm)
    {
        if (clip == null || bpm <= 0f)
        {
            return 0f;
        }

        List<float> onsets = DetectOnsetTimes(clip, 1.3f);
        if (onsets.Count == 0)
        {
            return 0f;
        }

        float secPerBeat = 60f / bpm;
        const int phaseBuckets = 16;
        int[] votes = new int[phaseBuckets];

        for (int i = 0; i < onsets.Count; i++)
        {
            float phase = Mathf.Repeat(onsets[i], secPerBeat) / secPerBeat;
            int bucket = Mathf.Clamp(Mathf.FloorToInt(phase * phaseBuckets), 0, phaseBuckets - 1);
            votes[bucket]++;
        }

        int bestBucket = 0;
        int bestVotes = -1;
        for (int b = 0; b < phaseBuckets; b++)
        {
            if (votes[b] > bestVotes)
            {
                bestVotes = votes[b];
                bestBucket = b;
            }
        }

        return (bestBucket / (float)phaseBuckets) * secPerBeat;
    }

    public IEnumerator AnalyzeClipAsync(AudioClip clip, Action<float, float, List<float>> onCompleted)
    {
        yield return null;
        float bpm = CalculateBPM(clip);
        yield return null;
        float offset = EstimateFirstBeatOffset(clip, bpm);
        yield return null;
        List<float> onsets = DetectOnsetTimes(clip, 1.35f);
        onCompleted?.Invoke(bpm, offset, onsets);
    }

    private static float[] BuildEnergyEnvelope(AudioClip clip, out int sampleRate, out int windowSize)
    {
        sampleRate = clip.frequency;
        int channelCount = Mathf.Max(1, clip.channels);
        int sampleCount = clip.samples * channelCount;

        float[] samples = new float[sampleCount];
        clip.GetData(samples, 0);

        int monoLength = sampleCount / channelCount;
        float[] monoSamples = new float[monoLength];
        for (int i = 0, j = 0; i < monoLength; i++, j += channelCount)
        {
            float sum = 0f;
            for (int c = 0; c < channelCount; c++)
            {
                sum += samples[j + c];
            }
            monoSamples[i] = sum / channelCount;
        }

        windowSize = 1024;
        int numWindows = monoSamples.Length / windowSize;
        float[] energyBuffer = new float[numWindows];

        for (int i = 0; i < numWindows; i++)
        {
            float sum = 0f;
            int baseIdx = i * windowSize;
            for (int j = 0; j < windowSize; j++)
            {
                float sample = monoSamples[baseIdx + j];
                sum += sample * sample;
            }
            energyBuffer[i] = Mathf.Sqrt(sum / windowSize);
        }

        return energyBuffer;
    }

    private static List<int> DetectPeakIndices(float[] energyBuffer, int historySize, float thresholdMultiplier)
    {
        List<int> peakIndices = new List<int>();
        if (energyBuffer == null || energyBuffer.Length <= historySize * 2 + 1)
        {
            return peakIndices;
        }

        for (int i = historySize; i < energyBuffer.Length - historySize; i++)
        {
            float localSum = 0f;
            for (int j = i - historySize; j <= i + historySize; j++)
            {
                localSum += energyBuffer[j];
            }

            float localAverage = localSum / (historySize * 2 + 1);
            if (energyBuffer[i] > localAverage * thresholdMultiplier && energyBuffer[i] > 0.01f)
            {
                peakIndices.Add(i);
                i += 10;
            }
        }

        return peakIndices;
    }
}