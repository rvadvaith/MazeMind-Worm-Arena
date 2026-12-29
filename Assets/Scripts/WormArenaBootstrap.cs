using System.Collections.Generic;
using UnityEngine;

public class WormArenaBootstrap : MonoBehaviour
{
    public static WormArenaBootstrap Instance;
    public Material[] wormMaterials;
    public int foodCount = 10;
    public int foodBatchSize = 10;
    public float roundDuration = 120f;
    public bool roundFinished;
    int playerTotalScore;
    bool playerRespawning;
    bool foodRefillScheduled;
    const int MaxWorms = 8;
    const int MaxFood = 10;
    const float FoodRespawnDelay = 2f;
    public float arenaRadius = 48f;
    public List<FoodOrb> foods = new List<FoodOrb>();
    public List<WormAgent> worms = new List<WormAgent>();
    public WormAgent player;
    public int kills;
    public bool gameOver;
    public bool started;
    public float elapsed;
    GUIStyle titleStyle, hudStyle, smallStyle;
    Material frogFoodMaterial;
    public enum AIDifficulty { Easy, Medium, Hard }
    public AIDifficulty aiDifficulty = AIDifficulty.Medium;

    void Start()
    {
        Instance = this;
        started = false;
        Application.targetFrameRate = 120;
        SetupLighting();
        CreateArena();
        CreateMaterials();
        SpawnFood(MaxFood);
        player = SpawnWorm("YOU", new Vector3(0, 0.7f, 0), 0, true, 8);
        string[] names = { "Nova", "Crimson", "Volt", "Pixel", "Comet", "Shadow", "Jelly" };
        for (int i = 0; i < names.Length; i++)
        {
            Vector2 p = Random.insideUnitCircle * 32f;
            SpawnWorm(names[i], new Vector3(p.x, 0.7f, p.y), (i % (wormMaterials.Length - 1)) + 1, false, Random.Range(6, 12));
        }
        SetupCamera();
    }

    void Update()
    {
        if (!started && !gameOver) { if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit(); return; }
        if (gameOver) { if (Input.GetKeyDown(KeyCode.R)) RestartGame(); return; }
        elapsed += Time.deltaTime;
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
        if (elapsed >= roundDuration) { FinishRound(); return; }
        // Refill missing food only after a 2-second delay; never exceed ten active food items.
        foods.RemoveAll(f => f == null);
        if (foods.Count < MaxFood && !foodRefillScheduled) StartCoroutine(RefillFoodAfterDelay());
    }

    void SetupLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.27f, 0.32f, 0.48f);
        RenderSettings.fog = true; RenderSettings.fogColor = new Color(0.025f, 0.035f, 0.09f); RenderSettings.fogDensity = 0.004f;
        GameObject sun = new GameObject("Moonlight"); Light l = sun.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.35f; l.color = new Color(0.55f, 0.72f, 1f); sun.transform.rotation = Quaternion.Euler(50, -35, 0);
    }

    Material MakeMat(string name, Color c, float metallic = 0.2f, float smooth = 0.75f, bool emission = false)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        Material m = new Material(s); m.name = name; m.color = c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emission && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.4f); }
        return m;
    }

    void CreateMaterials()
    {
        wormMaterials = new Material[] {
            MakeMat("Player cyan", new Color(0.05f,0.75f,1f), .55f,.9f,true),
            MakeMat("Neon coral", new Color(1f,.12f,.22f),.4f,.85f,true),
            MakeMat("Electric lime", new Color(.25f,1f,.25f),.35f,.8f,true),
            MakeMat("Violet", new Color(.62f,.15f,1f),.5f,.9f,true),
            MakeMat("Gold", new Color(1f,.58f,.05f),.55f,.85f,true),
            MakeMat("Pink", new Color(1f,.1f,.65f),.45f,.9f,true)
        };
    }

    void CreateArena()
    {
        Material floor = MakeMat("Obsidian floor", new Color(.035f,.055f,.13f),.72f,.86f);
        GameObject baseFloor = GameObject.CreatePrimitive(PrimitiveType.Cylinder); baseFloor.name = "Arena floor"; baseFloor.transform.position = new Vector3(0,-.45f,0); baseFloor.transform.localScale = new Vector3(arenaRadius*2,.8f,arenaRadius*2); baseFloor.GetComponent<Renderer>().material = floor;
        Material edge = MakeMat("Neon arena rim", new Color(.05f,.42f,1f),.45f,.8f,true);
        GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rim.name="Glowing boundary"; rim.transform.position=new Vector3(0,-.05f,0); rim.transform.localScale=new Vector3(arenaRadius*2+.8f,.15f,arenaRadius*2+.8f); rim.GetComponent<Renderer>().material=edge;
        GameObject inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder); inner.name="Arena surface"; inner.transform.position=new Vector3(0,.02f,0); inner.transform.localScale=new Vector3(arenaRadius*2-.5f,.12f,arenaRadius*2-.5f); inner.GetComponent<Renderer>().material=floor;
        // Clean arena: no decorative floating dots or crystal clutter.
    }

    void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam == null) { GameObject c = new GameObject("Main Camera"); c.tag="MainCamera"; cam=c.AddComponent<Camera>(); }
        cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.015f,.025f,.07f); cam.fieldOfView=55; cam.nearClipPlane=.1f; cam.farClipPlane=250;
        ArenaCamera follow=cam.GetComponent<ArenaCamera>(); if(follow==null) follow=cam.gameObject.AddComponent<ArenaCamera>(); follow.target=player.transform;
    }

    public WormAgent SpawnWorm(string n, Vector3 pos, int materialIndex, bool isPlayer, int length)
    {
        worms.RemoveAll(existing => existing == null);
        if (worms.Count >= MaxWorms) return null;
        GameObject root=new GameObject("Worm - "+n); root.transform.position=pos;
        WormAgent w=root.AddComponent<WormAgent>(); w.Initialize(n, wormMaterials[materialIndex % wormMaterials.Length], isPlayer, length, arenaRadius);
        worms.Add(w); return w;
    }

    public void SpawnFood(int count)
    {
        // Use the user's actual frog image from Assets/Resources/FrogFood.png.
        // A transparent unlit shader keeps the white/transparent background from becoming a tile.
        if (frogFoodMaterial == null)
        {
            Texture2D frogTexture = Resources.Load<Texture2D>("FrogFood");
            if (frogTexture == null)
                Debug.LogError("MazeMind: FrogFood.png was not found. Place it at Assets/Resources/FrogFood.png.");

            Shader frogShader = Shader.Find("Sprites/Default");
            if (frogShader == null) frogShader = Shader.Find("Unlit/Transparent");
            if (frogShader == null) frogShader = Shader.Find("Universal Render Pipeline/Unlit");
            frogFoodMaterial = new Material(frogShader);
            frogFoodMaterial.name = "Reference Frog Food - Transparent";
            frogFoodMaterial.color = Color.white;
            if (frogTexture != null) frogFoodMaterial.mainTexture = frogTexture;
            if (frogFoodMaterial.HasProperty("_BaseColor")) frogFoodMaterial.SetColor("_BaseColor", Color.white);
            if (frogFoodMaterial.HasProperty("_Color")) frogFoodMaterial.SetColor("_Color", Color.white);
            frogFoodMaterial.renderQueue = 3000;
        }
        int available = Mathf.Max(0, MaxFood - foods.Count);
        int toSpawn = Mathf.Min(count, available);
        for (int i = 0; i < toSpawn; i++)
        {
            Vector2 p = Random.insideUnitCircle * (arenaRadius - 4f);
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "Frog Food (2D)";
            // Stand the 2D frog upright above the floor; FoodOrb billboards it toward the camera.
            g.transform.position = new Vector3(p.x, 1.15f, p.y);
            g.transform.localScale = new Vector3(2.6f, 1.95f, 1f);
            g.GetComponent<Renderer>().sharedMaterial = frogFoodMaterial;
            Collider oldCollider = g.GetComponent<Collider>();
            if (oldCollider != null) Destroy(oldCollider);
            SphereCollider trigger = g.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = .85f;
            Rigidbody rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            FoodOrb f = g.AddComponent<FoodOrb>(); f.value = 10; foods.Add(f);
        }
    }

    Texture2D CreateFrogTexture()
    {
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
        Color clear = new Color(0, 0, 0, 0);
        Color outline = new Color(.025f, .20f, .07f, 1f);
        Color green = new Color(.18f, .92f, .25f, 1f);
        Color lightGreen = new Color(.48f, 1f, .34f, 1f);
        Color white = new Color(1f, 1f, .86f, 1f);
        Color black = new Color(.025f, .04f, .025f, 1f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x - 15.5f) / 12.8f;
            float dy = (y - 14f) / 9.8f;
            bool body = dx * dx + dy * dy <= 1f;
            bool leftBump = (x - 8f) * (x - 8f) + (y - 23f) * (y - 23f) <= 25f;
            bool rightBump = (x - 23f) * (x - 23f) + (y - 23f) * (y - 23f) <= 25f;
            bool inOutline = ((dx * dx + dy * dy <= 1.18f) ||
                ((x - 8f) * (x - 8f) + (y - 23f) * (y - 23f) <= 38f) ||
                ((x - 23f) * (x - 23f) + (y - 23f) * (y - 23f) <= 38f));
            Color c = clear;
            if (inOutline) c = outline;
            if (body || leftBump || rightBump) c = green;
            if (body && x < 13 && y > 15) c = lightGreen;
            // Big cartoon eyes and pupils make the snack unmistakably frog-shaped.
            if ((x - 9f) * (x - 9f) + (y - 23f) * (y - 23f) <= 9f ||
                (x - 23f) * (x - 23f) + (y - 23f) * (y - 23f) <= 9f) c = white;
            if ((x - 10f) * (x - 10f) + (y - 23f) * (y - 23f) <= 2.5f ||
                (x - 24f) * (x - 24f) + (y - 23f) * (y - 23f) <= 2.5f) c = black;
            // A simple dark curved smile.
            if (y >= 10 && y <= 12 && x >= 10 && x <= 22 &&
                (y == 10 || x == 10 || x == 22)) c = outline;
            tex.SetPixel(x, y, c);
        }
        tex.Apply(false, true);
        return tex;
    }

    System.Collections.IEnumerator RefillFoodAfterDelay()
    {
        foodRefillScheduled = true;
        yield return new WaitForSeconds(FoodRespawnDelay);
        foods.RemoveAll(f => f == null);
        int missing = MaxFood - foods.Count;
        if (started && !roundFinished && missing > 0) SpawnFood(missing);
        foodRefillScheduled = false;
    }

    public void RemoveWorm(WormAgent w)
    {
        if (w == null || w.isDead) return; // Collision callbacks can fire several times in one frame.
        w.isDead = true;
        bool wasPlayer = w.isPlayer || w == player;
        if (!wasPlayer)
        {
            worms.Remove(w);
            string name = w.wormName;
            int matIndex = 1 + (Mathf.Abs(name.GetHashCode()) % Mathf.Max(1, wormMaterials.Length - 1));
            Destroy(w.gameObject);
            StartCoroutine(RespawnAI(name, matIndex));
            return;
        }

        // Remove every stale player entry so old lives cannot remain on the leaderboard.
        playerTotalScore = 0;
        worms.Remove(w);
        worms.RemoveAll(existing => existing == null || existing.isPlayer);
        if (player == w) player = null;
        Destroy(w.gameObject);
        if (!playerRespawning && !roundFinished) StartCoroutine(RespawnPlayer());
    }

    System.Collections.IEnumerator RespawnPlayer()
    {
        playerRespawning = true;
        yield return new WaitForSeconds(2f);
        if (started && !roundFinished)
        {
            // Keep a slot available for the player even if AI respawn timers overlap.
            worms.RemoveAll(existing => existing == null || existing.isDead || existing.isPlayer);
            if (worms.Count >= MaxWorms)
            {
                WormAgent aiToRemove = worms.Find(existing => existing != null && !existing.isPlayer);
                if (aiToRemove != null) { worms.Remove(aiToRemove); Destroy(aiToRemove.gameObject); }
            }
            player = SpawnWorm("YOU", new Vector3(Random.Range(-12f,12f), .7f, Random.Range(-12f,12f)), 0, true, 8);
            if (player != null)
            {
                player.score = 0;
                player.isDead = false;
                ArenaCamera follow = Camera.main != null ? Camera.main.GetComponent<ArenaCamera>() : null;
                if (follow != null) follow.target = player.transform;
            }
        }
        playerRespawning = false;
    }

    System.Collections.IEnumerator RespawnAI(string name, int matIndex)
    {
        yield return new WaitForSeconds(Random.Range(1.2f, 2.8f));
        if (started && !roundFinished)
        {
            worms.RemoveAll(existing => existing == null || existing.isDead);
            bool alreadyAlive = worms.Exists(existing => existing != null && !existing.isPlayer && existing.wormName == name);
            if (!alreadyAlive && worms.Count < MaxWorms)
                SpawnWorm(name, new Vector3(Random.Range(-30f,30f), .7f, Random.Range(-30f,30f)), matIndex, false, Random.Range(6,12));
        }
    }

    void FinishRound()
    {
        roundFinished = true;
        gameOver = true;
        started = true;
    }
    public void StartRound(float minutes)
    {
        roundDuration = minutes * 60f;
        RestartGame();
    }
    public void RestartGame(){ foreach(var w in worms) if(w!=null)Destroy(w.gameObject); foreach(var f in foods)if(f!=null)Destroy(f.gameObject); worms.Clear();foods.Clear();player=null;gameOver=false;roundFinished=false;playerRespawning=false;started=true;kills=0;elapsed=0;playerTotalScore=0;foodRefillScheduled=false;foodCount=MaxFood;foodBatchSize=MaxFood;SpawnFood(MaxFood);player=SpawnWorm("YOU",new Vector3(0,.7f,0),0,true,8);string[] names={"Nova","Crimson","Volt","Pixel","Comet","Shadow","Jelly"};for(int i=0;i<names.Length;i++){Vector2 p=Random.insideUnitCircle*32;SpawnWorm(names[i],new Vector3(p.x,.7f,p.y),(i%(wormMaterials.Length-1))+1,false,Random.Range(6,12));}if(Camera.main!=null){ArenaCamera follow=Camera.main.GetComponent<ArenaCamera>();if(follow!=null)follow.target=player.transform;} }

    void OnGUI()
    {
        if(titleStyle==null){titleStyle=new GUIStyle(GUI.skin.label){fontSize=28,fontStyle=FontStyle.Bold};titleStyle.normal.textColor=Color.white;hudStyle=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};hudStyle.normal.textColor=Color.white;smallStyle=new GUIStyle(GUI.skin.label){fontSize=13};smallStyle.normal.textColor=new Color(.65f,.85f,1f);}
        if(!started && !gameOver)
        {
            GUI.color=new Color(.015f,.025f,.08f,.94f); GUI.Box(new Rect(0,0,Screen.width,Screen.height),GUIContent.none); GUI.color=Color.white;
            GUIStyle big=new GUIStyle(titleStyle){fontSize=46,alignment=TextAnchor.MiddleCenter};
            GUIStyle sub=new GUIStyle(hudStyle){fontSize=18,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(Screen.width/2-330,Screen.height/2-150,660,70),"MAZEMIND",big);
            GUI.Label(new Rect(Screen.width/2-330,Screen.height/2-88,660,40),"W O R M   A R E N A",sub);
            GUI.Label(new Rect(Screen.width/2-330,Screen.height/2-42,660,35),"GROW  •  SURVIVE  •  COMPETE",smallStyle);
            GUI.Label(new Rect(Screen.width/2-300,Screen.height/2+2,600,28),"AI DIFFICULTY",sub);
            float dbw=104, dgap=10, dtotal=dbw*3+dgap*2, dsx=Screen.width/2-dtotal/2;
            AIDifficulty[] diffs={AIDifficulty.Easy,AIDifficulty.Medium,AIDifficulty.Hard};
            for(int i=0;i<diffs.Length;i++)
                if(GUI.Button(new Rect(dsx+i*(dbw+dgap),Screen.height/2+32,dbw,36),(aiDifficulty==diffs[i]?"✓ ":"")+diffs[i].ToString().ToUpper())) aiDifficulty=diffs[i];
            GUI.Label(new Rect(Screen.width/2-300,Screen.height/2+76,600,28),"CHOOSE ROUND LENGTH",sub);
            float bw=86, gap=12, total=bw*4+gap*3, sx=Screen.width/2-total/2;
            float[] mins={1f,2f,3f,5f};
            for(int i=0;i<mins.Length;i++) if(GUI.Button(new Rect(sx+i*(bw+gap),Screen.height/2+108,bw,40),mins[i].ToString("0")+" MIN")) StartRound(mins[i]);
            GUI.Label(new Rect(Screen.width/2-300,Screen.height/2+157,600,24),"Mouse: steer     SPACE: boost     ESC: quit",sub);
            GUI.Label(new Rect(Screen.width/2-300,Screen.height/2+184,600,24),"Max 10 frogs; replenished 2 seconds after eating.",smallStyle);
            return;
        }
        GUI.color=new Color(.02f,.035f,.09f,.86f);GUI.Box(new Rect(18,18,330,142),GUIContent.none);GUI.color=Color.white;
        GUI.Label(new Rect(32,24,300,38),"MAZEMIND  /  WORM ARENA",titleStyle);
        GUI.Label(new Rect(32,66,290,24),"SCORE  "+(player?player.score:0)+"     LENGTH  "+(player?player.segments.Count:0),hudStyle);
        GUI.Label(new Rect(32,94,290,24),"ELIMINATIONS  "+kills+"     LEFT  "+FormatTime(Mathf.Max(0,roundDuration-elapsed)),smallStyle);
        GUI.Label(new Rect(32,119,290,24),"BOOST  "+(player?Mathf.RoundToInt(player.BoostPercent):0)+"%",smallStyle);
        GUI.color=new Color(.02f,.035f,.09f,.86f);GUI.Box(new Rect(Screen.width-245,18,225,245),GUIContent.none);GUI.color=Color.white;GUI.Label(new Rect(Screen.width-228,27,195,28),"LIVE LEADERBOARD",hudStyle);
        worms.RemoveAll(w => w == null || w.isDead);
        List<WormAgent> ranking = new List<WormAgent>();
        HashSet<string> seenNames = new HashSet<string>();
        foreach (WormAgent candidate in worms)
        {
            if (candidate == null || candidate.isDead) continue;
            // Only the current player instance is allowed to appear as YOU.
            if (candidate.isPlayer && candidate != player) continue;
            string displayName = candidate.isPlayer ? "YOU" : candidate.wormName;
            if (seenNames.Add(displayName)) ranking.Add(candidate);
        }
        ranking.Sort((a,b) => b.score.CompareTo(a.score));
        for (int i=0; i<Mathf.Min(8, ranking.Count); i++)
        {
            WormAgent rw = ranking[i];
            GUI.color = rw.isPlayer && rw == player ? new Color(0.25f, 1f, 0.55f) : Color.white;
            GUI.Label(new Rect(Screen.width-228,58+i*23,200,22),(i+1)+".  "+(rw.isPlayer ? "YOU" : rw.wormName)+"   "+rw.score,smallStyle);
        }
        GUI.color = Color.white;
        DrawMinimap();
        GUI.color=new Color(.02f,.035f,.09f,.86f);GUI.Box(new Rect(18,Screen.height-72,440,54),GUIContent.none);GUI.color=Color.white;GUI.Label(new Rect(30,Screen.height-64,420,24),"MOUSE: STEER   •   SPACE: BOOST",hudStyle);GUI.Label(new Rect(30,Screen.height-42,420,20),"Collect orbs, grow, and outscore the AI rivals.",smallStyle);
        if(gameOver){GUI.color=new Color(.01f,.02f,.06f,.94f);GUI.Box(new Rect(Screen.width/2-260,Screen.height/2-155,520,310),GUIContent.none);GUI.color=Color.white;GUIStyle center=new GUIStyle(titleStyle){alignment=TextAnchor.MiddleCenter,fontSize=34};GUI.Label(new Rect(Screen.width/2-230,Screen.height/2-132,460,48),"ROUND COMPLETE",center);List<WormAgent> finalRank=new List<WormAgent>(worms);finalRank.Sort((a,b)=>b.score.CompareTo(a.score));string winner=finalRank.Count>0?finalRank[0].wormName:"No winner";int winningScore=finalRank.Count>0?finalRank[0].score:0;GUI.Label(new Rect(Screen.width/2-220,Screen.height/2-78,440,30),"WINNER: "+winner+"  •  SCORE: "+winningScore,hudStyle);GUI.Label(new Rect(Screen.width/2-220,Screen.height/2-42,440,26),"Your score: "+(player != null && !player.isDead ? player.score : 0)+"     Eliminations: "+kills,smallStyle);if(GUI.Button(new Rect(Screen.width/2-100,Screen.height/2+3,200,42),"PLAY AGAIN  [R]"))RestartGame();if(GUI.Button(new Rect(Screen.width/2-100,Screen.height/2+55,200,34),"MAIN MENU")){RestartGame();started=false;}}
    }
    void DrawMinimap()
    {
        float size=150, x=Screen.width-size-28, y=Screen.height-size-28, scale=size/(arenaRadius*2f);
        GUI.color=new Color(.01f,.025f,.06f,.88f);GUI.Box(new Rect(x-7,y-27,size+14,size+34),GUIContent.none);GUI.color=Color.white;GUI.Label(new Rect(x,y-24,size,20),"ARENA MAP",smallStyle);
        foreach(var w in worms){if(w==null)continue;float px=x+size*.5f+w.transform.position.x*scale, py=y+size*.5f+w.transform.position.z*scale;GUI.color=w.isPlayer?Color.cyan:new Color(1f,.28f,.45f);GUI.DrawTexture(new Rect(px-3,py-3,6,6),Texture2D.whiteTexture);}
        GUI.color=Color.white;
    }
    string FormatTime(float t){int s=(int)t;return (s/60).ToString("00")+":"+(s%60).ToString("00");}
}
