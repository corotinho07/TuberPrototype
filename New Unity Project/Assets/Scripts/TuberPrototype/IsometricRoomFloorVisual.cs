using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class IsometricRoomFloorVisual : MonoBehaviour
    {
        [Header("Alinhamento com IsometricRoomGrid")]
        [Min(1)] public int gridWidth = 8;
        [Min(1)] public int gridHeight = 8;
        [Min(0.1f)] public float tileWidth = 1f;
        [Min(0.1f)] public float tileHeight = 0.5f;
        public Vector2 originOffset = Vector2.zero;
        [Tooltip("Marque se a celula (0,0) da grade estiver centralizada na origem.")]
        public bool centerCellsOnGridPoints = false;
        [Tooltip("Mantem o piso atras dos moveis (Z = 0).")]
        public float floorZOffset = 1f;

        [Header("Visual do Piso")]
        [Range(0f, 0.2f)] public float tileGap = 0.04f;
        public Color floorColorA = new Color(0.82f, 0.67f, 0.50f, 1f);
        public Color floorColorB = new Color(0.75f, 0.59f, 0.43f, 1f);
        public Color gridLineColor = new Color(0.45f, 0.34f, 0.24f, 1f);

        [Header("Paredes do Quarto")]
        public bool showWalls = true;
        [Min(0.5f)] public float wallHeight = 2.8f;
        public Color leftWallColor = new Color(0.27f, 0.25f, 0.38f, 1f);
        public Color rightWallColor = new Color(0.22f, 0.20f, 0.32f, 1f);

        private Mesh runtimeMesh;
        private Material runtimeMaterial;
        private bool needsRebuild = true;

        private void OnEnable()
        {
            needsRebuild = true;
            RebuildFloor();
        }

        private void Start()
        {
            RebuildFloor();
        }

        private void OnValidate()
        {
            needsRebuild = true;
        }

        private void Update()
        {
            if (needsRebuild)
            {
                RebuildFloor();
            }
        }

        private void OnDestroy()
        {
            if (runtimeMesh != null)
            {
                if (Application.isPlaying) Destroy(runtimeMesh);
                else DestroyImmediate(runtimeMesh);
            }

            if (runtimeMaterial != null)
            {
                if (Application.isPlaying) Destroy(runtimeMaterial);
                else DestroyImmediate(runtimeMaterial);
            }
        }

        [ContextMenu("Reconstruir Piso")]
        public void RebuildFloor()
        {
            needsRebuild = false;

            MeshFilter meshFilter = GetComponent<MeshFilter>();
            MeshRenderer meshRenderer = GetComponent<MeshRenderer>();

            if (runtimeMesh == null)
            {
                runtimeMesh = new Mesh
                {
                    name = "IsometricRoomFloorMesh",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            if (runtimeMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Unlit/Color");

                runtimeMaterial = new Material(shader)
                {
                    name = "IsometricRoomFloorMat",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            meshFilter.sharedMesh = runtimeMesh;
            meshRenderer.sharedMaterial = runtimeMaterial;

            List<Vector3> vertices = new List<Vector3>();
            List<Color> colors = new List<Color>();
            List<int> triangles = new List<int>();

            float shift = centerCellsOnGridPoints ? -0.5f : 0f;
            float minX = shift;
            float minY = shift;
            float maxX = gridWidth + shift;
            float maxY = gridHeight + shift;

            // 1. Paredes de fundo (atras do piso)
            if (showWalls)
            {
                float wallZ = floorZOffset + 0.03f;
                Vector3 leftCorner = GridToWorld(minX, maxY, wallZ);
                Vector3 topCorner = GridToWorld(maxX, maxY, wallZ);
                Vector3 rightCorner = GridToWorld(maxX, minY, wallZ);
                Vector3 up = Vector3.up * wallHeight;

                AddQuad(vertices, colors, triangles, leftCorner, leftCorner + up, topCorner + up, topCorner, leftWallColor);
                AddQuad(vertices, colors, triangles, topCorner, topCorner + up, rightCorner + up, rightCorner, rightWallColor);
            }

            // 2. Base escura (cria as linhas da grade entre os pisos)
            float baseZ = floorZOffset + 0.02f;
            AddQuad(
                vertices, colors, triangles,
                GridToWorld(minX, minY, baseZ),
                GridToWorld(minX, maxY, baseZ),
                GridToWorld(maxX, maxY, baseZ),
                GridToWorld(maxX, minY, baseZ),
                gridLineColor
            );

            // 3. Tiles individuais em xadrez suave
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    float x0 = x + shift + tileGap;
                    float y0 = y + shift + tileGap;
                    float x1 = x + 1 + shift - tileGap;
                    float y1 = y + 1 + shift - tileGap;

                    Color tileColor = ((x + y) % 2 == 0) ? floorColorA : floorColorB;

                    AddQuad(
                        vertices, colors, triangles,
                        GridToWorld(x0, y0, floorZOffset),
                        GridToWorld(x0, y1, floorZOffset),
                        GridToWorld(x1, y1, floorZOffset),
                        GridToWorld(x1, y0, floorZOffset),
                        tileColor
                    );
                }
            }

            runtimeMesh.Clear();
            runtimeMesh.SetVertices(vertices);
            runtimeMesh.SetColors(colors);
            runtimeMesh.SetTriangles(triangles, 0);
            runtimeMesh.RecalculateBounds();
        }

        private Vector3 GridToWorld(float x, float y, float z)
        {
            float wx = (x - y) * (tileWidth * 0.5f) + originOffset.x;
            float wy = (x + y) * (tileHeight * 0.5f) + originOffset.y;
            return new Vector3(wx, wy, z);
        }

        private static void AddQuad(
            List<Vector3> vertices,
            List<Color> colors,
            List<int> triangles,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            Color color)
        {
            int start = vertices.Count;
            vertices.Add(v0);
            vertices.Add(v1);
            vertices.Add(v2);
            vertices.Add(v3);

            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);

            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);

            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }
    }
}