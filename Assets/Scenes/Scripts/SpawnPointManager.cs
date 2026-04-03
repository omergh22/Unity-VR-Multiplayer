using UnityEngine;

public class SpawnPointManager : MonoBehaviour
{
    public Transform[] spawnPoints;

    // נחזיר Spawn Point אקראי
    public Transform GetRandomSpawnPoint()
    {
        if (spawnPoints.Length == 0)
            return null;

        int index = Random.Range(0, spawnPoints.Length);
        return spawnPoints[index];
    }
}
