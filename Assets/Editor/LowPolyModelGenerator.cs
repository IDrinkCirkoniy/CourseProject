using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class LowPolyModelGenerator
{
    private class ObjBuilder
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int[]> faces = new List<int[]>();

        public void AddBox(Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] p =
            {
                center + new Vector3(-h.x, -h.y, -h.z),
                center + new Vector3( h.x, -h.y, -h.z),
                center + new Vector3( h.x,  h.y, -h.z),
                center + new Vector3(-h.x,  h.y, -h.z),
                center + new Vector3(-h.x, -h.y,  h.z),
                center + new Vector3( h.x, -h.y,  h.z),
                center + new Vector3( h.x,  h.y,  h.z),
                center + new Vector3(-h.x,  h.y,  h.z)
            };

            AddQuad(p[0], p[3], p[2], p[1]); // -Z
            AddQuad(p[5], p[6], p[7], p[4]); // +Z
            AddQuad(p[4], p[7], p[3], p[0]); // -X
            AddQuad(p[1], p[2], p[6], p[5]); // +X
            AddQuad(p[3], p[7], p[6], p[2]); // +Y
            AddQuad(p[4], p[0], p[1], p[5]); // -Y
        }

        public void AddFrustum(Vector3 baseCenter, float bottomRadiusX, float bottomRadiusZ, float topRadiusX, float topRadiusZ, float height, int sides = 10, bool capBottom = true, bool capTop = true)
        {
            int[] bottomRing = new int[sides];
            int[] topRing = new int[sides];

            for (int i = 0; i < sides; i++)
            {
                float angle = (i / (float)sides) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                Vector3 vb = baseCenter + new Vector3(cos * bottomRadiusX, 0f, sin * bottomRadiusZ);
                Vector3 vt = baseCenter + new Vector3(cos * topRadiusX, height, sin * topRadiusZ);

                bottomRing[i] = AddVert(vb, new Vector2(i / (float)sides, 0f));
                topRing[i] = AddVert(vt, new Vector2(i / (float)sides, 1f));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                faces.Add(new[] { bottomRing[i], topRing[i], topRing[next], bottomRing[next] });
            }

            if (capBottom && bottomRadiusX > 0.001f && bottomRadiusZ > 0.001f)
            {
                int cBot = AddVert(baseCenter, new Vector2(0.5f, 0.5f));
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    faces.Add(new[] { cBot, bottomRing[i], bottomRing[next] });
                }
            }

            if (capTop && topRadiusX > 0.001f && topRadiusZ > 0.001f)
            {
                int cTop = AddVert(baseCenter + Vector3.up * height, new Vector2(0.5f, 0.5f));
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    faces.Add(new[] { cTop, topRing[next], topRing[i] });
                }
            }
        }

        public void AddGear(Vector3 baseCenter, float innerR, float outerR, float height, int teeth = 8)
        {
            int segs = teeth * 2;
            int[] bot = new int[segs];
            int[] top = new int[segs];

            for (int i = 0; i < segs; i++)
            {
                float r = (i % 2 == 0) ? outerR : innerR;
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * r;
                float z = Mathf.Sin(a) * r;
                bot[i] = AddVert(baseCenter + new Vector3(x, 0f, z), new Vector2(i / (float)segs, 0f));
                top[i] = AddVert(baseCenter + new Vector3(x, height, z), new Vector2(i / (float)segs, 1f));
            }

            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                faces.Add(new[] { bot[i], top[i], top[next], bot[next] });
            }

            int cBot = AddVert(baseCenter, new Vector2(0.5f, 0.5f));
            int cTop = AddVert(baseCenter + Vector3.up * height, new Vector2(0.5f, 0.5f));
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                faces.Add(new[] { cBot, bot[i], bot[next] });
                faces.Add(new[] { cTop, top[next], top[i] });
            }
        }

        private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int ia = AddVert(a, new Vector2(0f, 0f));
            int ib = AddVert(b, new Vector2(0f, 1f));
            int ic = AddVert(c, new Vector2(1f, 1f));
            int id = AddVert(d, new Vector2(1f, 0f));
            faces.Add(new[] { ia, ib, ic, id });
        }

        private int AddVert(Vector3 v, Vector2 uv)
        {
            verts.Add(v);
            uvs.Add(uv);
            return verts.Count; // 1-based for OBJ
        }

        public void WriteToFile(string path, string objectName)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"# Generated Low-Poly OBJ: {objectName}");
            sb.AppendLine($"o {objectName}");

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "v {0:F5} {1:F5} {2:F5}", v.x, v.y, v.z));
            }

            for (int i = 0; i < uvs.Count; i++)
            {
                Vector2 u = uvs[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "vt {0:F5} {1:F5}", u.x, u.y));
            }

            for (int i = 0; i < faces.Count; i++)
            {
                int[] f = faces[i];
                if (f.Length == 3)
                {
                    sb.AppendLine($"f {f[0]}/{f[0]} {f[1]}/{f[1]} {f[2]}/{f[2]}");
                }
                else if (f.Length == 4)
                {
                    sb.AppendLine($"f {f[0]}/{f[0]} {f[1]}/{f[1]} {f[2]}/{f[2]} {f[3]}/{f[3]}");
                }
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }

    public static bool EnsureAllModelsGenerated()
    {
        string lampShadePath = "Assets/Art/Models/Environment/Lamp_Shade.obj";
        string lampBulbPath = "Assets/Art/Models/Environment/Lamp_Bulb.obj";
        string buttonCapPath = "Assets/Art/Models/Environment/DeskButtonCap.obj";
        string deskPath = "Assets/Art/Models/Environment/CatDesk.obj";
        string plasticSample = "Assets/Art/Models/Trash/Plastic/Plastic_Bottle_Intact.obj";
        string texSample = "Assets/Art/Textures/Trash/Metal_Barrel.png";

        bool alreadyExists = File.Exists(lampShadePath)
            && File.Exists(lampBulbPath)
            && File.Exists(buttonCapPath)
            && File.Exists(deskPath)
            && File.Exists(plasticSample)
            && File.Exists(texSample);
        if (alreadyExists)
        {
            return false;
        }

        GenerateAllModels();
        return true;
    }

    [MenuItem("Tools/RhythmSort/Generate LowPoly Lamp & Trash Models")]
    public static void GenerateAllModels()
    {
        // 1. Промышленный подвесной светильник (плафон + трубка, и отдельная колба для свечения)
        var shade = new ObjBuilder();
        shade.AddFrustum(new Vector3(0f, 0f, 0f), 0.42f, 0.42f, 0.14f, 0.14f, 0.28f, 10, false, true); // Конусный плафон
        shade.AddFrustum(new Vector3(0f, 0.28f, 0f), 0.10f, 0.10f, 0.10f, 0.10f, 0.12f, 8);             // Патрон
        shade.AddFrustum(new Vector3(0f, 0.40f, 0f), 0.03f, 0.03f, 0.03f, 0.03f, 0.70f, 6);             // Штанга к потолку
        shade.WriteToFile("Assets/Art/Models/Environment/Lamp_Shade.obj", "Lamp_Shade");

        var bulb = new ObjBuilder();
        bulb.AddFrustum(new Vector3(0f, 0.03f, 0f), 0.11f, 0.11f, 0.08f, 0.08f, 0.16f, 8);
        bulb.WriteToFile("Assets/Art/Models/Environment/Lamp_Bulb.obj", "Lamp_Bulb");

        // 2. ПЛАСТИК (3 варианта: Бутылка, Стакан, Канистра)
        // 2.1 Бутылка
        var pBottle = new ObjBuilder();
        pBottle.AddFrustum(Vector3.zero, 0.16f, 0.16f, 0.16f, 0.16f, 0.42f, 8);
        pBottle.AddFrustum(new Vector3(0f, 0.42f, 0f), 0.16f, 0.16f, 0.06f, 0.06f, 0.12f, 8);
        pBottle.AddFrustum(new Vector3(0f, 0.54f, 0f), 0.065f, 0.065f, 0.065f, 0.065f, 0.07f, 8);
        pBottle.WriteToFile("Assets/Art/Models/Trash/Plastic/Plastic_Bottle_Intact.obj", "Plastic_Bottle_Intact");

        var pBottleCrushed = new ObjBuilder();
        pBottleCrushed.AddFrustum(Vector3.zero, 0.26f, 0.12f, 0.24f, 0.10f, 0.08f, 8);
        pBottleCrushed.AddBox(new Vector3(0f, 0.05f, 0.16f), new Vector3(0.10f, 0.06f, 0.10f));
        pBottleCrushed.WriteToFile("Assets/Art/Models/Trash/Plastic/Plastic_Bottle_Crushed.obj", "Plastic_Bottle_Crushed");

        // 2.2 Стакан с крышкой
        var pCup = new ObjBuilder();
        pCup.AddFrustum(Vector3.zero, 0.13f, 0.13f, 0.19f, 0.19f, 0.42f, 10);
        pCup.AddFrustum(new Vector3(0f, 0.42f, 0f), 0.21f, 0.21f, 0.20f, 0.20f, 0.05f, 10);
        pCup.AddFrustum(new Vector3(0.03f, 0.47f, 0f), 0.02f, 0.02f, 0.02f, 0.02f, 0.16f, 6);
        pCup.WriteToFile("Assets/Art/Models/Trash/Plastic/Plastic_Cup_Intact.obj", "Plastic_Cup_Intact");

        var pCupCrushed = new ObjBuilder();
        pCupCrushed.AddFrustum(Vector3.zero, 0.26f, 0.16f, 0.24f, 0.14f, 0.09f, 10);
        pCupCrushed.WriteToFile("Assets/Art/Models/Trash/Plastic/Plastic_Cup_Crushed.obj", "Plastic_Cup_Crushed");

        // 2.3 Канистра
        var pCanister = new ObjBuilder();
        pCanister.AddBox(new Vector3(0f, 0.26f, 0f), new Vector3(0.36f, 0.52f, 0.24f));
        pCanister.AddBox(new Vector3(0.09f, 0.55f, 0f), new Vector3(0.10f, 0.08f, 0.10f));
        pCanister.AddBox(new Vector3(-0.08f, 0.53f, 0f), new Vector3(0.14f, 0.06f, 0.08f));
        pCanister.WriteToFile("Assets/Art/Models/Trash/Plastic/Plastic_Canister_Intact.obj", "Plastic_Canister_Intact");

        var pCanisterCrushed = new ObjBuilder();
        pCanisterCrushed.AddBox(new Vector3(0f, 0.06f, 0f), new Vector3(0.46f, 0.12f, 0.34f));
        pCanisterCrushed.WriteToFile("Assets/Art/Models/Trash/Plastic/Plastic_Canister_Crushed.obj", "Plastic_Canister_Crushed");

        // 3. КАРТОН (3 варианта: Коробка, Тубус, Пакет-картон)
        // 3.1 Коробка
        var cBox = new ObjBuilder();
        cBox.AddBox(new Vector3(0f, 0.24f, 0f), new Vector3(0.46f, 0.48f, 0.42f));
        cBox.AddBox(new Vector3(0f, 0.49f, 0f), new Vector3(0.48f, 0.03f, 0.44f));
        cBox.WriteToFile("Assets/Art/Models/Trash/Cardboard/Cardboard_Box_Intact.obj", "Cardboard_Box_Intact");

        var cBoxCrushed = new ObjBuilder();
        cBoxCrushed.AddBox(new Vector3(0f, 0.05f, 0f), new Vector3(0.58f, 0.10f, 0.52f));
        cBoxCrushed.WriteToFile("Assets/Art/Models/Trash/Cardboard/Cardboard_Box_Crushed.obj", "Cardboard_Box_Crushed");

        // 3.2 Тубус
        var cTube = new ObjBuilder();
        cTube.AddFrustum(Vector3.zero, 0.17f, 0.17f, 0.17f, 0.17f, 0.56f, 10);
        cTube.AddFrustum(new Vector3(0f, 0.56f, 0f), 0.18f, 0.18f, 0.18f, 0.18f, 0.05f, 10);
        cTube.WriteToFile("Assets/Art/Models/Trash/Cardboard/Cardboard_Tube_Intact.obj", "Cardboard_Tube_Intact");

        var cTubeCrushed = new ObjBuilder();
        cTubeCrushed.AddFrustum(Vector3.zero, 0.28f, 0.16f, 0.28f, 0.16f, 0.09f, 10);
        cTubeCrushed.WriteToFile("Assets/Art/Models/Trash/Cardboard/Cardboard_Tube_Crushed.obj", "Cardboard_Tube_Crushed");

        // 3.3 Тетрапак
        var cCarton = new ObjBuilder();
        cCarton.AddBox(new Vector3(0f, 0.24f, 0f), new Vector3(0.28f, 0.48f, 0.28f));
        cCarton.AddFrustum(new Vector3(0f, 0.48f, 0f), 0.19f, 0.19f, 0.04f, 0.14f, 0.14f, 4);
        cCarton.WriteToFile("Assets/Art/Models/Trash/Cardboard/Cardboard_Carton_Intact.obj", "Cardboard_Carton_Intact");

        var cCartonCrushed = new ObjBuilder();
        cCartonCrushed.AddBox(new Vector3(0f, 0.05f, 0f), new Vector3(0.38f, 0.10f, 0.46f));
        cCartonCrushed.WriteToFile("Assets/Art/Models/Trash/Cardboard/Cardboard_Carton_Crushed.obj", "Cardboard_Carton_Crushed");

        // 4. МЕТАЛЛ (3 варианта: Банка, Бочка, Шестерня)
        // 4.1 Жестяная банка
        var mCan = new ObjBuilder();
        mCan.AddFrustum(Vector3.zero, 0.17f, 0.17f, 0.17f, 0.17f, 0.44f, 10);
        mCan.AddFrustum(new Vector3(0f, 0.42f, 0f), 0.18f, 0.18f, 0.18f, 0.18f, 0.04f, 10);
        mCan.AddFrustum(Vector3.zero, 0.18f, 0.18f, 0.18f, 0.18f, 0.04f, 10);
        mCan.WriteToFile("Assets/Art/Models/Trash/Metal/Metal_Can_Intact.obj", "Metal_Can_Intact");

        var mCanCrushed = new ObjBuilder();
        mCanCrushed.AddFrustum(Vector3.zero, 0.24f, 0.24f, 0.22f, 0.22f, 0.08f, 10);
        mCanCrushed.WriteToFile("Assets/Art/Models/Trash/Metal/Metal_Can_Crushed.obj", "Metal_Can_Crushed");

        // 4.2 Бочка / ведро
        var mBarrel = new ObjBuilder();
        mBarrel.AddFrustum(Vector3.zero, 0.22f, 0.22f, 0.24f, 0.24f, 0.52f, 10);
        mBarrel.AddFrustum(new Vector3(0f, 0.18f, 0f), 0.245f, 0.245f, 0.245f, 0.245f, 0.04f, 10);
        mBarrel.AddFrustum(new Vector3(0f, 0.36f, 0f), 0.255f, 0.255f, 0.255f, 0.255f, 0.04f, 10);
        mBarrel.WriteToFile("Assets/Art/Models/Trash/Metal/Metal_Barrel_Intact.obj", "Metal_Barrel_Intact");

        var mBarrelCrushed = new ObjBuilder();
        mBarrelCrushed.AddFrustum(Vector3.zero, 0.30f, 0.30f, 0.28f, 0.28f, 0.10f, 10);
        mBarrelCrushed.WriteToFile("Assets/Art/Models/Trash/Metal/Metal_Barrel_Crushed.obj", "Metal_Barrel_Crushed");

        // 4.3 Шестерня
        var mGear = new ObjBuilder();
        mGear.AddGear(Vector3.zero, 0.20f, 0.28f, 0.18f, 8);
        mGear.AddFrustum(new Vector3(0f, 0.18f, 0f), 0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 8);
        mGear.WriteToFile("Assets/Art/Models/Trash/Metal/Metal_Gear_Intact.obj", "Metal_Gear_Intact");

        var mGearCrushed = new ObjBuilder();
        mGearCrushed.AddGear(Vector3.zero, 0.24f, 0.32f, 0.07f, 8);
        mGearCrushed.WriteToFile("Assets/Art/Models/Trash/Metal/Metal_Gear_Crushed.obj", "Metal_Gear_Crushed");

        // 5. Промышленная кнопка пульта (основание + грибовидная шляпка)
        var btnBase = new ObjBuilder();
        btnBase.AddBox(new Vector3(0f, 0.03f, 0f), new Vector3(0.42f, 0.06f, 0.42f));
        btnBase.AddFrustum(new Vector3(0f, 0.06f, 0f), 0.17f, 0.17f, 0.15f, 0.15f, 0.05f, 8);
        btnBase.WriteToFile("Assets/Art/Models/Environment/DeskButtonBase.obj", "DeskButtonBase");

        var btnCap = new ObjBuilder();
        btnCap.AddFrustum(new Vector3(0f, 0f, 0f), 0.11f, 0.11f, 0.11f, 0.11f, 0.04f, 10);
        btnCap.AddFrustum(new Vector3(0f, 0.04f, 0f), 0.15f, 0.15f, 0.14f, 0.14f, 0.055f, 10);
        btnCap.AddFrustum(new Vector3(0f, 0.095f, 0f), 0.14f, 0.14f, 0.09f, 0.09f, 0.025f, 10);
        btnCap.WriteToFile("Assets/Art/Models/Environment/DeskButtonCap.obj", "DeskButtonCap");

        // 6. Стол-пульт Кота (ножки, перекладины, тумба с ящиками, столешница на Y=1.10, боковой щиток)
        var desk = new ObjBuilder();
        // 4 угловые ножки (Y = 0..0.96)
        desk.AddBox(new Vector3(-0.88f, 0.48f, -0.48f), new Vector3(0.14f, 0.96f, 0.14f));
        desk.AddBox(new Vector3( 0.88f, 0.48f, -0.48f), new Vector3(0.14f, 0.96f, 0.14f));
        desk.AddBox(new Vector3(-0.88f, 0.48f,  0.48f), new Vector3(0.14f, 0.96f, 0.14f));
        desk.AddBox(new Vector3( 0.88f, 0.48f,  0.48f), new Vector3(0.14f, 0.96f, 0.14f));
        // Нижние перекладины
        desk.AddBox(new Vector3(0f, 0.16f,  0.48f), new Vector3(1.76f, 0.08f, 0.08f));
        desk.AddBox(new Vector3(-0.88f, 0.16f, 0f), new Vector3(0.08f, 0.08f, 0.96f));
        desk.AddBox(new Vector3( 0.88f, 0.16f, 0f), new Vector3(0.08f, 0.08f, 0.96f));
        // Корпус/тумба с ящиками под столешницей (Y = 0.44..0.96)
        desk.AddBox(new Vector3(0f, 0.70f, 0f), new Vector3(1.66f, 0.52f, 0.94f));
        // Ручки ящиков спереди (Z = -0.49)
        desk.AddBox(new Vector3(-0.42f, 0.82f, -0.49f), new Vector3(0.32f, 0.05f, 0.05f));
        desk.AddBox(new Vector3( 0.42f, 0.82f, -0.49f), new Vector3(0.32f, 0.05f, 0.05f));
        desk.AddBox(new Vector3(-0.42f, 0.58f, -0.49f), new Vector3(0.32f, 0.05f, 0.05f));
        desk.AddBox(new Vector3( 0.42f, 0.58f, -0.49f), new Vector3(0.32f, 0.05f, 0.05f));
        // Столешница с вылетом (Y = 0.96..1.10)
        desk.AddBox(new Vector3(0f, 1.03f, 0f), new Vector3(2.04f, 0.14f, 1.24f));
        // Небольшой приборный блок слева на столе (не мешает кнопке в центре)
        desk.AddBox(new Vector3(-0.68f, 1.18f, 0.22f), new Vector3(0.38f, 0.16f, 0.34f));
        desk.WriteToFile("Assets/Art/Models/Environment/CatDesk.obj", "CatDesk");

        GeneratePixelTextures();

        AssetDatabase.Refresh();
        Debug.Log("LowPolyModelGenerator: сгенерированы модели лампы, кнопки, 9 вариантов мусора и пиксельные текстуры!");
    }

    private static void GeneratePixelTextures()
    {
        // Окружение
        SavePixelTex("Assets/Art/Textures/Environment/Lamp_Shade.png", (x, y, s) =>
        {
            Color32 baseCol = new Color32(46, 54, 52, 255);
            if (y < 6 || y > s - 5) return new Color32(78, 88, 84, 255);
            if (y == 12 && x % 16 == 4) return new Color32(120, 128, 122, 255);
            return AddNoise(baseCol, x, y, 8);
        });

        SavePixelTex("Assets/Art/Textures/Environment/DeskButtonBase.png", (x, y, s) =>
        {
            if (x < 3 || x >= s - 3 || y < 3 || y >= s - 3) return new Color32(34, 38, 40, 255);
            if ((x == 8 || x == s - 9) && (y == 8 || y == s - 9)) return new Color32(150, 155, 150, 255);
            if (y > 46 && (x + y) % 12 < 6) return new Color32(198, 152, 32, 255);
            return AddNoise(new Color32(62, 68, 70, 255), x, y, 6);
        });

        SavePixelTex("Assets/Art/Textures/Environment/DeskButtonCap.png", (x, y, s) =>
        {
            if (y > 48) return AddNoise(new Color32(236, 92, 56, 255), x, y, 10);
            if (y < 14) return AddNoise(new Color32(142, 36, 26, 255), x, y, 6);
            return AddNoise(new Color32(204, 56, 38, 255), x, y, 8);
        });

        // Пластик (более тёмные, насыщенные оттенки)
        SavePixelTex("Assets/Art/Textures/Trash/Plastic_Bottle.png", (x, y, s) =>
        {
            if (y >= 20 && y <= 34)
            {
                if (y <= 22 || y >= 32) return new Color32(168, 176, 184, 255);
                return new Color32(22, 62, 114, 255);
            }
            if (y > 50) return new Color32(158, 42, 34, 255);
            if (y % 8 == 0) return new Color32(58, 112, 154, 255);
            return AddNoise(new Color32(38, 86, 128, 255), x, y, 7);
        });

        SavePixelTex("Assets/Art/Textures/Trash/Plastic_Cup.png", (x, y, s) =>
        {
            if (y >= 48) return new Color32(168, 166, 158, 255);
            if (x % 16 < 8) return AddNoise(new Color32(152, 144, 132, 255), x, y, 6);
            return AddNoise(new Color32(136, 36, 32, 255), x, y, 6);
        });

        SavePixelTex("Assets/Art/Textures/Trash/Plastic_Canister.png", (x, y, s) =>
        {
            if (y > 52) return new Color32(28, 30, 32, 255);
            if (y >= 24 && y <= 38 && x >= 16 && x <= 48) return new Color32(166, 138, 38, 255);
            return AddNoise(new Color32(132, 42, 28, 255), x, y, 8);
        });

        // Картон
        SavePixelTex("Assets/Art/Textures/Trash/Cardboard_Box.png", (x, y, s) =>
        {
            if (x >= 26 && x <= 38) return AddNoise(new Color32(198, 178, 128, 255), x, y, 5);
            if (y < 3 || y >= s - 3 || x < 3 || x >= s - 3) return new Color32(126, 92, 54, 255);
            if (y >= 12 && y <= 20 && x >= 8 && x <= 22) return new Color32(72, 50, 32, 255);
            return AddNoise(new Color32(178, 136, 86, 255), x, y, 9);
        });

        SavePixelTex("Assets/Art/Textures/Trash/Cardboard_Tube.png", (x, y, s) =>
        {
            if ((x + y) % 14 < 2) return new Color32(120, 88, 52, 255);
            return AddNoise(new Color32(162, 124, 78, 255), x, y, 8);
        });

        SavePixelTex("Assets/Art/Textures/Trash/Cardboard_Carton.png", (x, y, s) =>
        {
            if (y >= 22 && y <= 40) return new Color32(64, 138, 186, 255);
            if (y > 46) return new Color32(216, 224, 228, 255);
            return AddNoise(new Color32(234, 232, 220, 255), x, y, 6);
        });

        // Металл
        SavePixelTex("Assets/Art/Textures/Trash/Metal_Can.png", (x, y, s) =>
        {
            if (y >= 16 && y <= 44)
            {
                if (y <= 19 || y >= 41) return new Color32(214, 62, 46, 255);
                return AddNoise(new Color32(228, 224, 212, 255), x, y, 6);
            }
            if (y % 6 == 0) return new Color32(130, 138, 144, 255);
            return AddNoise(new Color32(182, 188, 194, 255), x, y, 8);
        });

        SavePixelTex("Assets/Art/Textures/Trash/Metal_Barrel.png", (x, y, s) =>
        {
            if (y >= 24 && y <= 38)
            {
                return ((x / 8) % 2 == 0)
                    ? new Color32(214, 168, 36, 255)
                    : new Color32(42, 44, 46, 255);
            }
            if (y == 14 || y == 48) return new Color32(58, 72, 78, 255);
            return AddNoise(new Color32(78, 108, 118, 255), x, y, 9);
        });

        SavePixelTex("Assets/Art/Textures/Trash/Metal_Gear.png", (x, y, s) =>
        {
            if (y < 7 || y > s - 7) return new Color32(244, 246, 250, 255);
            if (y >= 24 && y <= 40) return AddNoise(new Color32(224, 126, 34, 255), x, y, 6);
            if (x % 16 == 8 && (y == 14 || y == 50)) return new Color32(52, 56, 62, 255);
            return AddNoise(new Color32(214, 220, 228, 255), x, y, 8);
        });
    }

    private static void SavePixelTex(string path, System.Func<int, int, int, Color32> pixelFunc)
    {
        const int size = 64;
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "");
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                pixels[y * size + x] = pixelFunc(x, y, size);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static Color32 AddNoise(Color32 c, int x, int y, int amplitude)
    {
        int hash = ((x * 73856093) ^ (y * 19349663)) & 0xFF;
        int delta = (hash % (amplitude * 2 + 1)) - amplitude;
        byte r = (byte)Mathf.Clamp(c.r + delta, 0, 255);
        byte g = (byte)Mathf.Clamp(c.g + delta, 0, 255);
        byte b = (byte)Mathf.Clamp(c.b + delta, 0, 255);
        return new Color32(r, g, b, c.a);
    }
}
