using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Burst;
using System;
using System.Collections.Generic;
using static CombatUnitEntity;

public class JobsPhysics
{
    public readonly static int LayerMaskForPlayer = 1 << LayerMask.NameToLayer("Enemy");
    public readonly static int LayerMaskForEnemy = 1 << LayerMask.NameToLayer("Player");

    /// <summary>
    /// 多线程搜索范围内的碰撞体
    /// </summary>
    /// <param name="selfCamp">自己的阵营</param>
    /// <param name="points">中心点数组</param>
    /// <param name="radius">半径</param>
    /// <param name="maxCount">最大返回碰撞体数量</param>
    /// <returns>返回碰撞体实例 ID 列表</returns>
    public static NativeArray<int> OverlapSphere(CombatFlag selfCamp, Vector3[] points, float radius, int maxCount)
    {
        if (maxCount < 1) return default;
        int queryCount = points.Length;
        NativeArray<int> hitColliderIds = new NativeArray<int>(maxCount * queryCount, Allocator.TempJob);

        int colliderIndex = 0;
        for (int i = 0; i < queryCount; i++)
        {
            var colliders = Physics.OverlapSphere(points[i], radius, selfCamp == CombatFlag.Player ? LayerMaskForPlayer : LayerMaskForEnemy);
            for (int j = 0; j < colliders.Length && colliderIndex < maxCount * queryCount; j++)
            {
                hitColliderIds[colliderIndex++] = colliders[j].GetInstanceID();
            }
        }

        return hitColliderIds;
    }

    /// <summary>
    /// 获取最近的requireCount个目标
    /// </summary>
    /// <param name="selfCamp"></param>
    /// <param name="points"></param>
    /// <param name="radius"></param>
    /// <param name="perRequireCount"></param>
    /// <returns></returns>
    public static NativeArray<int> OverlapSphereNearest(CombatFlag selfCamp, Vector3[] points, float radius, int perRequireCount = -1)
    {
        float perUnitArea = Mathf.PI * Mathf.Pow(0.5f, 2); // 一个碰撞单位圆的面积
        float targetArea = Mathf.PI * Mathf.Pow(radius, 2); // 检测范围的面积
        int maxCount = Mathf.CeilToInt(targetArea / perUnitArea); // 通过面积大致得到最大索敌个数，再根据距离筛选出最近的目标
        if (perRequireCount == -1) perRequireCount = maxCount;
        if (perRequireCount > 0)
        {
            var hitColliderIds = OverlapSphere(selfCamp, points, radius, maxCount);
            if (hitColliderIds.IsCreated)
            {
                var closestHits = FindClosestHits(points, hitColliderIds, perRequireCount);
                hitColliderIds.Dispose();
                return closestHits;
            }
        }
        return default;
    }

    private static NativeArray<int> FindClosestHits(Vector3[] points, NativeArray<int> hitColliderIds, int count)
    {
        int pointCount = points.Length;
        NativeArray<float> closestDistances = new NativeArray<float>(count, Allocator.Temp);
        NativeArray<int> closestHits = new NativeArray<int>(pointCount * count, Allocator.Temp);
        int perPointHitCount = hitColliderIds.Length / pointCount;

        // 构建实例 ID 映射
        Dictionary<int, GameObject> instanceMap = new Dictionary<int, GameObject>();
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            instanceMap[go.GetInstanceID()] = go;
        }

        for (int queryIndex = 0; queryIndex < pointCount; queryIndex++)
        {
            int offsetIndex = queryIndex * count;
            var point = points[queryIndex];
            for (int i = 0; i < count; i++)
            {
                closestDistances[i] = float.MaxValue;
            }

            int startIdx = queryIndex * perPointHitCount;
            int endIdx = startIdx + perPointHitCount;

            for (int index = startIdx; index < endIdx; index++)
            {
                int instanceId = hitColliderIds[index];
                if (instanceId == 0) break;

                if (instanceMap.TryGetValue(instanceId, out GameObject obj))
                {
                    Collider collider = obj.GetComponent<Collider>();
                    if (collider != null && collider.TryGetComponent<CombatUnitEntity>(out var entity) && entity.Hp > 0)
                    {
                        float distance = Vector3.SqrMagnitude(entity.CachedTransform.position - point);

                        for (int i = 0; i < count; i++)
                        {
                            if (distance < closestDistances[i])
                            {
                                for (int j = count - 1; j > i; j--)
                                {
                                    closestDistances[j] = closestDistances[j - 1];
                                    closestHits[offsetIndex + j] = closestHits[offsetIndex + j - 1];
                                }
                                closestDistances[i] = distance;
                                closestHits[offsetIndex + i] = entity.Id;
                                break;
                            }
                        }
                    }
                }
            }
        }

        closestDistances.Dispose();
        return closestHits;
    }
}