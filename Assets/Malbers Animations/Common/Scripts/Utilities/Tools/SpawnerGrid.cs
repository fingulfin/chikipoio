// Last Change: 11/9/2026 1:05pm
using System.Collections;
using UnityEngine;

namespace MalbersAnimations
{
    /// <summary> Spawns a prefab on a Row x Column grid on Start. Used for stress/performance tests </summary>
    public class SpawnerGrid : MonoBehaviour
    {
        public GameObject prefabToSpawn;
        public int Row = 10;
        public int Column = 10;
        public float spacing = 5;

        [Tooltip("How many instances are spawned per frame. 0 spawns the whole grid on the first frame.\nInstantiating a full Animal costs several milliseconds, so spreading the spawn avoids a long hitch")]
        [Min(0)] public int SpawnPerFrame = 0;

        /// <summary> Starts the grid spawn, all at once or spread over several frames </summary>
        private void Start()
        {
            if (prefabToSpawn == null) { Debug.LogWarning($"[{name}] Spawner Grid has no Prefab To Spawn", this); return; }

            if (SpawnPerFrame > 0)
                StartCoroutine(C_SpawnGrid());
            else
                SpawnGrid();
        }

        /// <summary> Spawns the whole grid in a single frame </summary>
        private void SpawnGrid()
        {
            for (int x = 0; x < Row; x++)
                for (int y = 0; y < Column; y++)
                    Spawn(x, y);
        }

        /// <summary> Spawns the grid [SpawnPerFrame] instances at a time </summary>
        private IEnumerator C_SpawnGrid()
        {
            //Read the settings once: editing them in the inspector mid-spawn must not skew the grid or divide by zero
            int perFrame = Mathf.Max(1, SpawnPerFrame), rows = Row, columns = Column;
            var origin = transform.position;
            int count = 0;

            for (int x = 0; x < rows; x++)
            {
                for (int y = 0; y < columns; y++)
                {
                    Spawn(origin, x, y);

                    if (++count % perFrame == 0) yield return null;
                }
            }
        }

        /// <summary> Instantiates one prefab at the grid cell [x,y] from the spawner position </summary>
        private void Spawn(int x, int y) => Spawn(transform.position, x, y);

        /// <summary> Instantiates one prefab at the grid cell [x,y] from [origin] </summary>
        private void Spawn(Vector3 origin, int x, int y)
        {
            Vector3 spawnPosition = origin + new Vector3(x * spacing, 0f, y * spacing);
            Instantiate(prefabToSpawn, spawnPosition, Quaternion.identity);
        }

        /// <summary> Draws the grid cells in the Scene View </summary>
        private void OnDrawGizmos()
        {
            for (int x = 0; x < Row; x++)
            {
                for (int y = 0; y < Column; y++)
                {
                    Vector3 spawnPosition = transform.position + new Vector3(x * spacing, 0f, y * spacing);
                    Gizmos.DrawWireCube(spawnPosition, Vector3.one * spacing * 0.1f);
                }
            }
        }
    }
}
