using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TrashVariantGroup
{
    public TrashType trashType;
    public GameObject[] variantPrefabs;
}

public class TrashObjectPool : MonoBehaviour
{
    [SerializeField] private TrashVariantGroup[] variantGroups;
    [SerializeField] private int initialWarmupPerVariant = 6;

    private readonly Dictionary<TrashType, List<Queue<TrashController>>> poolsByType =
        new Dictionary<TrashType, List<Queue<TrashController>>>();
    private readonly Dictionary<TrashController, Queue<TrashController>> controllerToQueue =
        new Dictionary<TrashController, Queue<TrashController>>();
    private readonly List<TrashController> activeObjects = new List<TrashController>();

    private bool isWarmedUp;

    public void EnsureConfiguredFromFallbackPrefabs(GameObject[] fallbackPrefabs)
    {
        if (variantGroups != null && variantGroups.Length > 0)
        {
            if (!isWarmedUp)
            {
                Warmup(initialWarmupPerVariant);
            }
            return;
        }

        if (fallbackPrefabs == null || fallbackPrefabs.Length == 0)
        {
            return;
        }

        List<TrashVariantGroup> generated = new List<TrashVariantGroup>();
        for (int i = 0; i < fallbackPrefabs.Length && i < 3; i++)
        {
            if (fallbackPrefabs[i] == null)
            {
                continue;
            }

            generated.Add(new TrashVariantGroup
            {
                trashType = (TrashType)i,
                variantPrefabs = new[] { fallbackPrefabs[i] }
            });
        }

        variantGroups = generated.ToArray();
        Warmup(initialWarmupPerVariant);
    }

    public void Warmup(int countPerVariant)
    {
        if (isWarmedUp || variantGroups == null)
        {
            return;
        }

        poolsByType.Clear();
        int safeCount = Mathf.Max(1, countPerVariant);

        foreach (TrashVariantGroup group in variantGroups)
        {
            if (group == null || group.variantPrefabs == null || group.variantPrefabs.Length == 0)
            {
                continue;
            }

            if (!poolsByType.TryGetValue(group.trashType, out List<Queue<TrashController>> variantQueues))
            {
                variantQueues = new List<Queue<TrashController>>();
                poolsByType[group.trashType] = variantQueues;
            }

            for (int v = 0; v < group.variantPrefabs.Length; v++)
            {
                GameObject prefab = group.variantPrefabs[v];
                Queue<TrashController> queue = new Queue<TrashController>(safeCount);
                variantQueues.Add(queue);

                if (prefab == null)
                {
                    continue;
                }

                for (int c = 0; c < safeCount; c++)
                {
                    TrashController instance = CreatePooledInstance(prefab, queue);
                    if (instance != null)
                    {
                        queue.Enqueue(instance);
                    }
                }
            }
        }

        isWarmedUp = true;
    }

    public TrashController Acquire(TrashType trashType, int variantIndex = -1)
    {
        if (!isWarmedUp)
        {
            Warmup(initialWarmupPerVariant);
        }

        if (!poolsByType.TryGetValue(trashType, out List<Queue<TrashController>> variantQueues) ||
            variantQueues.Count == 0)
        {
            return null;
        }

        int chosenVariant = (variantIndex >= 0 && variantIndex < variantQueues.Count)
            ? variantIndex
            : UnityEngine.Random.Range(0, variantQueues.Count);

        Queue<TrashController> queue = variantQueues[chosenVariant];
        TrashController controller = null;

        while (queue.Count > 0 && controller == null)
        {
            controller = queue.Dequeue();
        }

        if (controller == null)
        {
            GameObject prefab = GetPrefabFor(trashType, chosenVariant);
            if (prefab != null)
            {
                controller = CreatePooledInstance(prefab, queue);
            }
        }

        if (controller != null)
        {
            controller.gameObject.SetActive(true);
            activeObjects.Add(controller);
        }

        return controller;
    }

    public void Release(TrashController controller)
    {
        if (controller == null)
        {
            return;
        }

        activeObjects.Remove(controller);
        controller.gameObject.SetActive(false);

        if (controllerToQueue.TryGetValue(controller, out Queue<TrashController> queue))
        {
            if (!queue.Contains(controller))
            {
                queue.Enqueue(controller);
            }
        }
        else
        {
            Destroy(controller.gameObject);
        }
    }

    public void ReleaseAllActive()
    {
        for (int i = activeObjects.Count - 1; i >= 0; i--)
        {
            if (i >= activeObjects.Count)
            {
                continue;
            }

            TrashController tc = activeObjects[i];
            if (tc != null)
            {
                tc.ReturnToPoolImmediate();
            }
        }

        activeObjects.Clear();
    }

    private TrashController CreatePooledInstance(GameObject prefab, Queue<TrashController> ownerQueue)
    {
        GameObject obj = Instantiate(prefab, transform);
        obj.SetActive(false);

        TrashController controller = obj.GetComponent<TrashController>();
        if (controller == null)
        {
            controller = obj.AddComponent<TrashController>();
        }

        controllerToQueue[controller] = ownerQueue;
        return controller;
    }

    private GameObject GetPrefabFor(TrashType trashType, int variantIndex)
    {
        if (variantGroups == null)
        {
            return null;
        }

        foreach (TrashVariantGroup group in variantGroups)
        {
            if (group != null && group.trashType == trashType &&
                group.variantPrefabs != null && variantIndex >= 0 && variantIndex < group.variantPrefabs.Length)
            {
                return group.variantPrefabs[variantIndex];
            }
        }

        return null;
    }
}
