using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Unity Ludo — complete 4-player Ludo by Muhammad Rashid.
/// Red / Green / Yellow / Blue, human or CPU per colour, dice, capture,
/// safe (star) cells, home column, exact finish, extra turn on 6/capture/finish.
/// Everything (board, pawns, dice, UI) is generated in code: no external assets.
/// </summary>
public class LudoGame : MonoBehaviour
{
    // ---------- Board data ----------
    // 52-cell main track as (row, col) on a 15x15 board. Red start = index 0.
    static readonly Vector2Int[] Track = BuildTrack();
    static Vector2Int[] BuildTrack()
    {
        var t = new List<Vector2Int>();
        for (int c = 1; c <= 5; c++) t.Add(new Vector2Int(6, c));          // red arm
        for (int r = 5; r >= 0; r--) t.Add(new Vector2Int(r, 6));
        t.Add(new Vector2Int(0, 7));
        for (int r = 0; r <= 5; r++) t.Add(new Vector2Int(r, 8));          // green arm
        for (int c = 9; c <= 14; c++) t.Add(new Vector2Int(6, c));
        t.Add(new Vector2Int(7, 14));
        for (int c = 14; c >= 9; c--) t.Add(new Vector2Int(8, c));         // yellow arm
        for (int r = 9; r <= 14; r++) t.Add(new Vector2Int(r, 8));
        t.Add(new Vector2Int(14, 7));
        for (int r = 14; r >= 9; r--) t.Add(new Vector2Int(r, 6));         // blue arm
        for (int c = 5; c >= 0; c--) t.Add(new Vector2Int(8, c));
        t.Add(new Vector2Int(7, 0));
        t.Add(new Vector2Int(6, 0));
        return t.ToArray(); // 52
    }
    static readonly int[] StartIndex = { 0, 13, 26, 39 };                  // R G Y B
    static readonly HashSet<int> Safe = new HashSet<int> { 0, 8, 13, 21, 26, 34, 39, 47 };
    // Home columns, progress 51..55
    static readonly Vector2Int[][] HomeCol =
    {
        new[]{new Vector2Int(7,1),new Vector2Int(7,2),new Vector2Int(7,3),new Vector2Int(7,4),new Vector2Int(7,5)},
        new[]{new Vector2Int(1,7),new Vector2Int(2,7),new Vector2Int(3,7),new Vector2Int(4,7),new Vector2Int(5,7)},
        new[]{new Vector2Int(7,13),new Vector2Int(7,12),new Vector2Int(7,11),new Vector2Int(7,10),new Vector2Int(7,9)},
        new[]{new Vector2Int(13,7),new Vector2Int(12,7),new Vector2Int(11,7),new Vector2Int(10,7),new Vector2Int(9,7)},
    };
    // Base yard top-left (row,col) per player: R top-left, G top-right, Y bottom-right, B bottom-left
    static readonly Vector2Int[] Yard = { new Vector2Int(0,0), new Vector2Int(0,9), new Vector2Int(9,9), new Vector2Int(9,0) };
    static readonly string[] Names = { "Red", "Green", "Yellow", "Blue" };
    static readonly Color[] Colors =
    {
        new Color(0.90f,0.16f,0.20f), new Color(0.10f,0.65f,0.28f),
        new Color(0.98f,0.76f,0.08f), new Color(0.12f,0.38f,0.92f)
    };

    const int Base = -1, Finished = 56;

    // ---------- State ----------
    int[,] pos = new int[4, 4];               // Base, 0..55 progress, Finished
    bool[] isCpu = { false, true, true, true };
    int turn = 0, dice = 0, sixStreak = 0;
    bool busy = true, awaitingMove = false, gameOver = false;
    List<int> movable = new List<int>();
    string message = "Welcome to Unity Ludo!";
    string log = "";
    GameObject[,] pawns = new GameObject[4, 4];
    GameObject diceCube;
    AudioSource audioSrc;
    Texture2D circleTex, whiteTex;
    System.Random rng = new System.Random();

    Vector3 CellPos(float row, float col, float y = 0f) => new Vector3(col - 7f, y, 7f - row);

    void Start()
    {
        Application.targetFrameRate = 60;
        circleTex = MakeCircleTexture();
        whiteTex = Texture2D.whiteTexture;
        audioSrc = gameObject.AddComponent<AudioSource>();
        BuildEnvironment();
        BuildBoard();
        BuildPawns();
        BuildDice();
        ResetGame();
        // Headless screenshot support: -screenshot <path>
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-screenshot") StartCoroutine(ScreenshotRoutine(args[i + 1]));
        if (Array.IndexOf(args, "-autotest") >= 0) StartCoroutine(AutoTest());
    }

    IEnumerator ScreenshotRoutine(string path)
    {
        // Put a lively mid-game position on the board for the shot.
        pos[0,0]=4; pos[0,1]=18; pos[1,0]=9; pos[1,1]=30; pos[2,0]=22; pos[2,1]=52;
        pos[3,0]=14; pos[3,1]=40; pos[0,2]=Finished; dice = 6;
        RefreshPawns(); message = "Red rolled a 6 — move a pawn!";
        yield return new WaitForSeconds(1.2f);
        ScreenCapture.CaptureScreenshot(path);
        yield return new WaitForSeconds(0.6f);
        Debug.Log("SCREENSHOT_SAVED " + path);
        Application.Quit();
    }

    // Logic self-test used in batch/CI runs: simulates full CPU games, asserts rules.
    IEnumerator AutoTest()
    {
        int games = 0;
        for (int g = 0; g < 30; g++)
        {
            for (int p = 0; p < 4; p++) for (int t = 0; t < 4; t++) pos[p, t] = Base;
            int cur = 0, guard = 0; bool won = false;
            while (!won && guard++ < 20000)
            {
                int roll = rng.Next(1, 7);
                var moves = LegalMoves(cur, roll);
                bool extra = roll == 6;
                if (moves.Count > 0)
                {
                    int pick = moves[rng.Next(moves.Count)];
                    extra |= ApplyMove(cur, pick, roll);
                }
                if (AllHome(cur)) { won = true; games++; break; }
                if (!extra) cur = (cur + 1) % 4;
            }
            if (!won) { Debug.LogError("AUTOTEST_FAIL game did not finish"); Application.Quit(1); yield break; }
        }
        // Rule spot-checks
        for (int p = 0; p < 4; p++) for (int t = 0; t < 4; t++) pos[p, t] = Base;
        if (LegalMoves(0, 5).Count != 0) { Debug.LogError("AUTOTEST_FAIL base needs 6"); Application.Quit(1); yield break; }
        if (LegalMoves(0, 6).Count != 4) { Debug.LogError("AUTOTEST_FAIL 6 leaves base"); Application.Quit(1); yield break; }
        pos[0,0] = 54;
        if (LegalMoves(0, 3).Contains(0)) { Debug.LogError("AUTOTEST_FAIL exact finish"); Application.Quit(1); yield break; }
        Debug.Log("AUTOTEST_PASS games=" + games);
        yield return null;
        Application.Quit(0);
    }

    // ---------- Scene building ----------
    Material Mat(Color c)
    {
        var sh = Shader.Find("Unlit/Color");
        var m = new Material(sh); m.color = c; return m;
    }
    Material LitMat(Color c)
    {
        var sh = Shader.Find("Standard");
        var m = new Material(sh); m.color = c;
        m.SetFloat("_Glossiness", 0.55f); return m;
    }
    GameObject Quad(Vector3 p, float w, float h, Color c, float rotY = 0f, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = p;
        go.transform.rotation = Quaternion.Euler(90f, rotY, 0f);
        go.transform.localScale = new Vector3(w, h, 1f);
        go.GetComponent<Renderer>().material = Mat(c);
        return go;
    }

    void BuildEnvironment()
    {
        var cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera"); c.tag = "MainCamera"; cam = c.AddComponent<Camera>(); }
        cam.transform.position = new Vector3(0f, 17.5f, -8.5f);
        cam.transform.LookAt(new Vector3(0f, 0f, 0.4f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.07f, 0.14f);
        cam.fieldOfView = 46f;
        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.15f;
        lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
        // Table
        Quad(new Vector3(0, -0.32f, 0), 60f, 60f, new Color(0.07f, 0.10f, 0.20f));
        // Board slab
        var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(slab.GetComponent<Collider>());
        slab.transform.position = new Vector3(0, -0.16f, 0);
        slab.transform.localScale = new Vector3(15.7f, 0.3f, 15.7f);
        slab.GetComponent<Renderer>().material = LitMat(new Color(0.13f, 0.10f, 0.22f));
    }

    Color CellColor(int r, int c)
    {
        // Yards
        for (int p = 0; p < 4; p++)
        {
            var y = Yard[p];
            if (r >= y.x && r < y.x + 6 && c >= y.y && c < y.y + 6)
            {
                bool inner = r >= y.x + 1 && r < y.x + 5 && c >= y.y + 1 && c < y.y + 5;
                return inner ? Color.white : Colors[p];
            }
        }
        // Centre
        if (r >= 6 && r <= 8 && c >= 6 && c <= 8) return new Color(0.16f, 0.14f, 0.30f);
        // Home columns
        for (int p = 0; p < 4; p++)
            foreach (var h in HomeCol[p]) if (h.x == r && h.y == c) return Colors[p];
        // Start cells
        for (int p = 0; p < 4; p++)
        {
            var s = Track[StartIndex[p]];
            if (s.x == r && s.y == c) return Colors[p];
        }
        return new Color(0.97f, 0.96f, 0.92f);
    }

    void BuildBoard()
    {
        var board = new GameObject("Board").transform;
        for (int r = 0; r < 15; r++)
            for (int c = 0; c < 15; c++)
            {
                bool inYard = (r < 6 || r > 8) && (c < 6 || c > 8);
                if (inYard && !IsYardBorderOrInner(r, c)) continue;
                Quad(CellPos(r, c, 0.001f), 0.96f, 0.96f, CellColor(r, c), 0f, board);
            }
        // Yard inner panels + base circles
        for (int p = 0; p < 4; p++)
        {
            var y = Yard[p];
            Quad(CellPos(y.x + 2.5f, y.y + 2.5f, 0.01f), 4.1f, 4.1f, Color.white, 0f, board);
            for (int t = 0; t < 4; t++)
            {
                var bp = BaseSpot(p, t);
                var ring = Quad(new Vector3(bp.x, 0.02f, bp.z), 1.05f, 1.05f, Colors[p], 0f, board);
                ring.GetComponent<Renderer>().material = CircleMat(Colors[p]);
                var inner = Quad(new Vector3(bp.x, 0.03f, bp.z), 0.88f, 0.88f, Color.white, 0f, board);
                inner.GetComponent<Renderer>().material = CircleMat(Color.white);
            }
        }
        // Safe-cell stars (dark diamonds)
        foreach (int idx in Safe)
        {
            var s = Track[idx];
            Quad(CellPos(s.x, s.y, 0.02f), 0.42f, 0.42f, new Color(0.25f, 0.22f, 0.35f), 45f, board);
        }
        // Centre diamonds in player colours
        Vector3[] centreOff = { new Vector3(-0.75f,0,0.75f), new Vector3(0.75f,0,0.75f), new Vector3(0.75f,0,-0.75f), new Vector3(-0.75f,0,-0.75f) };
        for (int p = 0; p < 4; p++)
            Quad(centreOff[p] + Vector3.up * 0.02f, 1.15f, 1.15f, Colors[p], 45f, board);
        // Direction arrows on home entries
        AddLabel("★", CellPos(7, 0, 0.05f), 0.7f, Color.black);
    }

    bool IsYardBorderOrInner(int r, int c) => true; // yards drawn as panels above; cells still fine underneath

    Material CircleMat(Color c)
    {
        var m = new Material(Shader.Find("Unlit/Transparent"));
        m.mainTexture = circleTex; m.color = c; return m;
    }

    void AddLabel(string text, Vector3 p, float size, Color c)
    {
        var go = new GameObject("Label");
        go.transform.position = p + Vector3.up * 0.05f;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text; tm.fontSize = 64; tm.characterSize = size * 0.16f;
        tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().material = font.material; }
    }

    Vector3 BaseSpot(int p, int t)
    {
        var y = Yard[p];
        float r = y.x + (t < 2 ? 1.6f : 3.9f);
        float c = y.y + (t % 2 == 0 ? 1.6f : 3.9f);
        return CellPos(r, c, 0f);
    }

    void BuildPawns()
    {
        for (int p = 0; p < 4; p++)
            for (int t = 0; t < 4; t++)
            {
                var root = new GameObject(Names[p] + "Pawn" + (t + 1));
                var baseDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(baseDisc.GetComponent<Collider>());
                baseDisc.transform.SetParent(root.transform, false);
                baseDisc.transform.localPosition = new Vector3(0, 0.09f, 0);
                baseDisc.transform.localScale = new Vector3(0.62f, 0.09f, 0.62f);
                baseDisc.GetComponent<Renderer>().material = LitMat(Colors[p]);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = new Vector3(0, 0.42f, 0);
                body.transform.localScale = new Vector3(0.42f, 0.34f, 0.42f);
                body.GetComponent<Renderer>().material = LitMat(Colors[p]);
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(head.GetComponent<Collider>());
                head.transform.SetParent(root.transform, false);
                head.transform.localPosition = new Vector3(0, 0.78f, 0);
                head.transform.localScale = Vector3.one * 0.38f;
                head.GetComponent<Renderer>().material = LitMat(Color.Lerp(Colors[p], Color.white, 0.35f));
                var col = root.AddComponent<SphereCollider>();
                col.center = new Vector3(0, 0.45f, 0); col.radius = 0.5f;
                var tag = root.AddComponent<PawnTag>(); tag.player = p; tag.token = t;
                pawns[p, t] = root;
            }
    }

    void BuildDice()
    {
        diceCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(diceCube.GetComponent<Collider>());
        diceCube.transform.position = new Vector3(9.6f, 0.55f, -5.5f);
        diceCube.transform.localScale = Vector3.one * 1.1f;
        diceCube.GetComponent<Renderer>().material = LitMat(Color.white);
        // Pips on top face for current value are drawn in the HUD; cube spins while rolling.
    }

    Texture2D MakeCircleTexture()
    {
        int s = 128; var tex = new Texture2D(s, s);
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(s/2f, s/2f)) / (s/2f);
            tex.SetPixel(x, y, new Color(1,1,1, d <= 1f ? 1f : 0f));
        }
        tex.Apply(); return tex;
    }

    // ---------- Rules ----------
    List<int> LegalMoves(int p, int roll)
    {
        var list = new List<int>();
        for (int t = 0; t < 4; t++)
        {
            int v = pos[p, t];
            if (v == Finished) continue;
            if (v == Base) { if (roll == 6) list.Add(t); }
            else if (v + roll <= Finished) list.Add(t);
        }
        return list;
    }
    bool AllHome(int p) { for (int t = 0; t < 4; t++) if (pos[p, t] != Finished) return false; return true; }
    int TrackIndex(int p, int progress) => (StartIndex[p] + progress) % 52;

    /// Applies a move instantly (logic). Returns true if it earns an extra turn (capture/finish).
    bool ApplyMove(int p, int t, int roll)
    {
        int from = pos[p, t];
        int to = from == Base ? 0 : from + roll;
        pos[p, t] = to;
        bool extra = to == Finished;
        if (to >= 0 && to <= 50)
        {
            int idx = TrackIndex(p, to);
            if (!Safe.Contains(idx))
                for (int op = 0; op < 4; op++)
                {
                    if (op == p) continue;
                    for (int ot = 0; ot < 4; ot++)
                        if (pos[op, ot] >= 0 && pos[op, ot] <= 50 && TrackIndex(op, pos[op, ot]) == idx)
                        { pos[op, ot] = Base; extra = true; }
                }
        }
        return extra;
    }

    Vector3 PawnWorldPos(int p, int t)
    {
        int v = pos[p, t];
        if (v == Base) return BaseSpot(p, t);
        if (v == Finished)
        {
            Vector3[] off = { new Vector3(-0.75f,0,0.75f), new Vector3(0.75f,0,0.75f), new Vector3(0.75f,0,-0.75f), new Vector3(-0.75f,0,-0.75f) };
            return off[p] + new Vector3((t % 2 - 0.5f) * 0.45f, 0, (t / 2 - 0.5f) * 0.45f);
        }
        Vector2Int cell = v <= 50 ? Track[TrackIndex(p, v)] : HomeCol[p][v - 51];
        // Offset pawns sharing a cell so all stay visible/clickable.
        var sharing = new List<int>();
        for (int op = 0; op < 4; op++) for (int ot = 0; ot < 4; ot++)
        {
            int ov = pos[op, ot];
            if (ov < 0 || ov > 55) continue;
            Vector2Int oc = ov <= 50 ? Track[TrackIndex(op, ov)] : HomeCol[op][ov - 51];
            if (oc == cell) sharing.Add(op * 4 + ot);
        }
        int k = sharing.IndexOf(p * 4 + t), n = Mathf.Max(1, sharing.Count);
        Vector3 basePos = CellPos(cell.x, cell.y, 0f);
        if (n == 1) return basePos;
        float ang = k * Mathf.PI * 2f / n;
        return basePos + new Vector3(Mathf.Cos(ang) * 0.24f, 0, Mathf.Sin(ang) * 0.24f);
    }

    void RefreshPawns()
    {
        for (int p = 0; p < 4; p++) for (int t = 0; t < 4; t++)
        {
            pawns[p, t].transform.position = PawnWorldPos(p, t);
            float s = (awaitingMove && p == turn && movable.Contains(t)) ? 1.18f : 1f;
            pawns[p, t].transform.localScale = Vector3.one * s;
        }
    }

    void ResetGame()
    {
        for (int p = 0; p < 4; p++) for (int t = 0; t < 4; t++) pos[p, t] = Base;
        turn = 0; dice = 0; sixStreak = 0; gameOver = false; awaitingMove = false; movable.Clear();
        message = Names[turn] + " to roll the dice.";
        log = "New game started. Roll a 6 to bring a pawn out.";
        RefreshPawns();
        busy = false;
        MaybeCpuTurn();
    }

    void MaybeCpuTurn()
    {
        if (!gameOver && isCpu[turn] && !busy) StartCoroutine(CpuTurn());
        else if (!gameOver && isCpu[turn]) StartCoroutine(CpuTurn());
    }

    IEnumerator CpuTurn()
    {
        busy = true;
        yield return new WaitForSeconds(0.7f);
        yield return RollDiceRoutine();
        if (awaitingMove)
        {
            yield return new WaitForSeconds(0.55f);
            int pick = ChooseCpuMove(turn, dice);
            if (pick >= 0) yield return MoveRoutine(turn, pick, dice);
        }
    }

    int ChooseCpuMove(int p, int roll)
    {
        int best = -1; float bestScore = -1e9f;
        foreach (int t in movable)
        {
            int from = pos[p, t];
            int to = from == Base ? 0 : from + roll;
            float score = to + rng.Next(0, 4);
            if (from == Base) score += 30;                    // leave base
            if (to == Finished) score += 60;                  // finish a pawn
            if (to >= 51) score += 18;                        // enter home column
            if (to <= 50)
            {
                int idx = TrackIndex(p, to);
                if (Safe.Contains(idx)) score += 14;
                for (int op = 0; op < 4; op++) if (op != p)
                    for (int ot = 0; ot < 4; ot++)
                        if (pos[op, ot] >= 0 && pos[op, ot] <= 50 && TrackIndex(op, pos[op, ot]) == idx && !Safe.Contains(idx))
                            score += 45;                      // capture
                // danger: opponent within 6 behind landing cell
                for (int op = 0; op < 4; op++) if (op != p)
                    for (int ot = 0; ot < 4; ot++)
                        if (pos[op, ot] >= 0 && pos[op, ot] <= 50)
                        {
                            int d = (idx - TrackIndex(op, pos[op, ot]) + 52) % 52;
                            if (d >= 1 && d <= 6 && !Safe.Contains(idx)) score -= 16;
                        }
            }
            if (score > bestScore) { bestScore = score; best = t; }
        }
        return best;
    }

    IEnumerator RollDiceRoutine()
    {
        busy = true; awaitingMove = false; movable.Clear(); RefreshPawns();
        float t = 0f;
        while (t < 0.55f)
        {
            t += Time.deltaTime;
            diceCube.transform.Rotate(420f * Time.deltaTime, 300f * Time.deltaTime, 180f * Time.deltaTime);
            diceCube.transform.position = new Vector3(9.6f, 0.55f + Mathf.Abs(Mathf.Sin(t * 14f)) * 0.7f, -5.5f);
            dice = rng.Next(1, 7);
            yield return null;
        }
        dice = rng.Next(1, 7);
        diceCube.transform.rotation = Quaternion.Euler(0, 25f, 0);
        diceCube.transform.position = new Vector3(9.6f, 0.55f, -5.5f);
        Beep(520f, 0.07f);
        if (dice == 6) sixStreak++; else sixStreak = 0;
        log = Names[turn] + " rolled " + dice + ".";
        if (sixStreak >= 3)
        {
            message = Names[turn] + " rolled three 6s — turn forfeited!";
            log = message; sixStreak = 0;
            yield return new WaitForSeconds(0.9f);
            EndTurn(false); yield break;
        }
        movable = LegalMoves(turn, dice);
        if (movable.Count == 0)
        {
            message = Names[turn] + " rolled " + dice + " — no move possible.";
            yield return new WaitForSeconds(0.9f);
            EndTurn(dice == 6);
            yield break;
        }
        awaitingMove = true;
        message = Names[turn] + " rolled " + dice + (isCpu[turn] ? "." : " — tap a glowing pawn.");
        RefreshPawns();
        busy = isCpu[turn]; // human waits for click; CPU continues in its coroutine
        if (!isCpu[turn] && movable.Count == 1)
        {
            // still let the player tap, but hint clearly
            message += " (one pawn can move)";
        }
    }

    IEnumerator MoveRoutine(int p, int t, int roll)
    {
        busy = true; awaitingMove = false;
        int from = pos[p, t];
        // Hop animation step by step
        if (from == Base)
        {
            pos[p, t] = 0;
            yield return HopTo(p, t, PawnWorldPos(p, t));
            Beep(700f, 0.08f);
        }
        else
        {
            for (int s = 1; s <= roll; s++)
            {
                pos[p, t] = from + s;
                yield return HopTo(p, t, PawnWorldPos(p, t), 0.16f);
                Beep(600f + s * 40f, 0.04f);
            }
            pos[p, t] = from; // rewind so ApplyMove does capture/finish logic once
        }
        bool capturedOrFinished = ApplyMove(p, t, roll);
        RefreshPawns();
        if (pos[p, t] == Finished) { message = Names[p] + " pawn reached HOME!"; Beep(880f, 0.15f); }
        else if (capturedOrFinished) { message = Names[p] + " captured an opponent pawn!"; Beep(300f, 0.15f); }
        log = message;
        yield return new WaitForSeconds(0.45f);
        if (AllHome(p))
        {
            gameOver = true; busy = false;
            message = "🏆 " + Names[p] + " WINS THE GAME!";
            log = message; Beep(1046f, 0.4f);
            yield break;
        }
        EndTurn(roll == 6 || capturedOrFinished);
    }

    IEnumerator HopTo(int p, int t, Vector3 target, float dur = 0.28f)
    {
        Vector3 start = pawns[p, t].transform.position;
        float e = 0f;
        while (e < dur)
        {
            e += Time.deltaTime;
            float k = Mathf.Clamp01(e / dur);
            Vector3 v = Vector3.Lerp(start, target, k);
            v.y += Mathf.Sin(k * Mathf.PI) * 0.45f;
            pawns[p, t].transform.position = v;
            yield return null;
        }
        pawns[p, t].transform.position = target;
    }

    void EndTurn(bool extra)
    {
        movable.Clear(); awaitingMove = false;
        if (!extra) { turn = (turn + 1) % 4; sixStreak = 0; }
        else message = Names[turn] + " gets an extra turn!";
        if (!gameOver && !extra) message = Names[turn] + " to roll the dice.";
        busy = false;
        RefreshPawns();
        if (!gameOver && isCpu[turn]) StartCoroutine(CpuTurn());
    }

    void Beep(float freq, float dur)
    {
        int rate = 22050; int n = (int)(rate * dur);
        var clip = AudioClip.Create("beep", n, 1, rate, false);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Sin(2f * Mathf.PI * freq * i / rate) * 0.25f * (1f - (float)i / n);
        clip.SetData(data, 0);
        audioSrc.PlayOneShot(clip);
    }

    void Update()
    {
        // Pulse movable pawns
        if (awaitingMove && !isCpu[turn])
        {
            float s = 1.12f + Mathf.Sin(Time.time * 6f) * 0.10f;
            foreach (int t in movable) pawns[turn, t].transform.localScale = Vector3.one * s;
        }
        if (awaitingMove && !isCpu[turn] && Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                var tag = hit.collider.GetComponent<PawnTag>();
                if (tag != null && tag.player == turn && movable.Contains(tag.token))
                    StartCoroutine(MoveRoutine(turn, tag.token, dice));
            }
        }
        // Space / Enter rolls for human
        if (!busy && !awaitingMove && !gameOver && !isCpu[turn] &&
            (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
            StartCoroutine(RollDiceRoutine());
    }

    // ---------- HUD (IMGUI, responsive) ----------
    void OnGUI()
    {
        float u = Mathf.Min(Screen.width, Screen.height) / 800f; // scale unit
        var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(34 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(0, 8 * u, Screen.width, 48 * u), "🎲 UNITY LUDO", title);
        var sub = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * u), alignment = TextAnchor.MiddleCenter };
        sub.normal.textColor = new Color(0.8f, 0.85f, 1f);
        GUI.Label(new Rect(0, 54 * u, Screen.width, 24 * u), "by Muhammad Rashid  •  Red vs Green vs Yellow vs Blue", sub);

        // Turn + message banner
        var banner = new GUIStyle(GUI.skin.box) { fontSize = (int)(19 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        banner.normal.textColor = Colors[turn];
        GUI.Box(new Rect(Screen.width / 2f - 310 * u, 82 * u, 620 * u, 40 * u), message, banner);

        // Player panels (corners)
        for (int p = 0; p < 4; p++)
        {
            float x = (p == 1 || p == 2) ? Screen.width - 196 * u : 12 * u;
            float y = (p >= 2) ? Screen.height - 118 * u : 128 * u;
            var st = new GUIStyle(GUI.skin.box) { fontSize = (int)(16 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            st.normal.textColor = Colors[p];
            int home = 0, outCount = 0;
            for (int t = 0; t < 4; t++) { if (pos[p,t] == Finished) home++; else if (pos[p,t] >= 0) outCount++; }
            string label = Names[p] + (isCpu[p] ? " (CPU)" : " (You)") + "\n🏠 " + home + "/4   ♟ out: " + outCount + (turn == p && !gameOver ? "\n▶ TURN" : "");
            GUI.Box(new Rect(x, y, 184 * u, 76 * u), label, st);
            var btn = new GUIStyle(GUI.skin.button) { fontSize = (int)(13 * u) };
            if (GUI.Button(new Rect(x + 22 * u, y + 80 * u, 140 * u, 26 * u), isCpu[p] ? "Make Human" : "Make CPU", btn))
            {
                isCpu[p] = !isCpu[p];
                if (p == turn && isCpu[p] && !busy && !gameOver) StartCoroutine(CpuTurn());
            }
        }

        // Dice face (bottom centre)
        float ds = 86 * u, dx = Screen.width / 2f - ds / 2f, dy = Screen.height - ds - 64 * u;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(dx, dy, ds, ds), whiteTex);
        GUI.color = Color.black;
        if (dice >= 1) DrawPips(dx, dy, ds, dice);
        GUI.color = Color.white;

        var bigBtn = new GUIStyle(GUI.skin.button) { fontSize = (int)(21 * u), fontStyle = FontStyle.Bold };
        bool canRoll = !busy && !awaitingMove && !gameOver && !isCpu[turn];
        GUI.enabled = canRoll;
        if (GUI.Button(new Rect(Screen.width / 2f - 130 * u, Screen.height - 54 * u, 260 * u, 44 * u),
                canRoll ? "🎲 ROLL DICE (Space)" : (gameOver ? "Game Over" : Names[turn] + " playing…"), bigBtn))
            StartCoroutine(RollDiceRoutine());
        GUI.enabled = true;
        if (GUI.Button(new Rect(Screen.width - 176 * u, 82 * u, 164 * u, 38 * u), "↻ New Game", bigBtn))
            ResetGame();

        var logStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * u), alignment = TextAnchor.MiddleCenter };
        logStyle.normal.textColor = new Color(0.85f, 0.9f, 1f);
        GUI.Label(new Rect(0, Screen.height - 160 * u, Screen.width, 24 * u), log, logStyle);

        if (gameOver)
        {
            var win = new GUIStyle(GUI.skin.box) { fontSize = (int)(40 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            win.normal.textColor = Colors[turn];
            GUI.Box(new Rect(Screen.width / 2f - 320 * u, Screen.height / 2f - 90 * u, 640 * u, 110 * u), message, win);
            if (GUI.Button(new Rect(Screen.width / 2f - 140 * u, Screen.height / 2f + 40 * u, 280 * u, 52 * u), "▶ Play Again", bigBtn))
                ResetGame();
        }
    }

    void DrawPips(float x, float y, float s, int value)
    {
        float r = s * 0.11f;
        float[] g = { 0.24f, 0.5f, 0.76f };
        var map = new Dictionary<int, int[]>
        {
            {1, new[]{4}}, {2, new[]{0,8}}, {3, new[]{0,4,8}},
            {4, new[]{0,2,6,8}}, {5, new[]{0,2,4,6,8}}, {6, new[]{0,2,3,5,6,8}}
        };
        foreach (int i in map[value])
        {
            float cx = x + g[i % 3] * s - r, cy = y + g[i / 3] * s - r;
            GUI.DrawTexture(new Rect(cx, cy, r * 2, r * 2), circleTex);
        }
    }
}

public class PawnTag : MonoBehaviour { public int player, token; }
