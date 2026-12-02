using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// AoE4CinemaHUD — Clean, zero-overlap Age of Empires IV HUD:
/// 1. Top-Left Resource Medallion Strip (Food, Wood, Gold, Pop icons + live counts + Match Timer).
/// 2. Bottom CenterZone Royal Kingdom Deck — AUTOMATICALLY HIDES whenever UnitInfoPanel,
///    BuildingInfoUI, BuildingActionsPanel, ResourceInfoPanel, or ResourceBuildingActionsPanel
///    is open so NOTHING EVER OVERLAPS!
/// 3. Cleans up duplicate LeftZone plain-text counters, hides stuck empty training bars,
///    and styles PausePanel cleanly with high-contrast parchment text.
/// </summary>
public class AoE4CinemaHUD : MonoBehaviour
{
    public static AoE4CinemaHUD Instance { get; private set; }

    private Canvas rootCanvas;
    private Transform centerZoneRef;
    private TMP_FontAsset sharedFont;

    private GameObject econBar;
    private TMP_Text foodValText, woodValText, goldValText, popValText, clockText;

    private GameObject centerDeck;
    private RawImage portraitRaw;
    private TMP_Text selectionTitleText;
    private TMP_Text selectionSubText;
    private TMP_Text armySummaryText;

    private Texture2D texFood, texWood, texGold, texPop;
    private Texture2D texPortTC, texPortVillager, texPortInfantry, texPortCavalry;

    private float matchSeconds;
    private float nextRefreshTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject host = new GameObject("[AoE4_Cinema_HUD]");
        Instance = host.AddComponent<AoE4CinemaHUD>();
        DontDestroyOnLoad(host);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        econBar = null;
        centerDeck = null;
        centerZoneRef = null;
        rootCanvas = null;
        matchSeconds = 0f;
        TryBuildHUD();
    }

    private void Start()
    {
        TryBuildHUD();
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return;

        matchSeconds += Time.deltaTime;

        if (econBar == null || centerDeck == null)
            TryBuildHUD();

        // STRICT ZERO-OVERLAP GUARD: Hide RoyalCommandDeck whenever ANY inspection panel in CenterZone is active!
        UpdateCenterDeckVisibility();

        if (Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + 0.20f;
            RefreshEconomyBar();
            if (centerDeck != null && centerDeck.activeSelf)
                RefreshCenterCommandDeck();
        }

        if (Input.GetKeyDown(KeyCode.Comma) || Input.GetKeyDown(KeyCode.F1))
            SelectScoutCavalry();
    }

    private void UpdateCenterDeckVisibility()
    {
        if (centerDeck == null || centerZoneRef == null) return;

        bool anyOtherPanelOpen = false;
        for (int i = 0; i < centerZoneRef.childCount; i++)
        {
            Transform child = centerZoneRef.GetChild(i);
            if (child == null || child.gameObject == centerDeck) continue;
            if (!child.gameObject.activeSelf) continue;

            // Ignore wrapper containers whose own children are all inactive (like ResourceBuildingUI wrapper)
            string n = child.name;
            if (n.IndexOf("ResourceBuildingUI", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                bool hasActiveSub = false;
                for (int c = 0; c < child.childCount; c++)
                    if (child.GetChild(c).gameObject.activeSelf) { hasActiveSub = true; break; }
                if (!hasActiveSub) continue;
            }

            anyOtherPanelOpen = true;
            break;
        }

        bool shouldShow = !anyOtherPanelOpen;
        if (centerDeck.activeSelf != shouldShow)
            centerDeck.SetActive(shouldShow);
    }

    private void LoadArtAssets()
    {
        if (texFood == null) texFood = Resources.Load<Texture2D>("HUD/icon_food");
        if (texWood == null) texWood = Resources.Load<Texture2D>("HUD/icon_wood");
        if (texGold == null) texGold = Resources.Load<Texture2D>("HUD/icon_gold");
        if (texPop  == null) texPop  = Resources.Load<Texture2D>("HUD/icon_pop");

        if (texPortTC       == null) texPortTC       = Resources.Load<Texture2D>("HUD/portrait_towncenter");
        if (texPortVillager == null) texPortVillager = Resources.Load<Texture2D>("HUD/portrait_villager");
        if (texPortInfantry == null) texPortInfantry = Resources.Load<Texture2D>("HUD/portrait_infantry");
        if (texPortCavalry  == null) texPortCavalry  = Resources.Load<Texture2D>("HUD/portrait_cavalry");
    }

    private void TryBuildHUD()
    {
        if (SceneManager.GetActiveScene().name.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return;

        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        foreach (var c in canvases)
        {
            if (c.isRootCanvas && (c.name == "Canvas" || c.GetComponent<CanvasScaler>() != null))
            {
                rootCanvas = c;
                break;
            }
        }
        if (rootCanvas == null) return;

        if (sharedFont == null)
        {
            TMP_Text sample = FindObjectOfType<TMP_Text>(true);
            if (sample != null) sharedFont = sample.font;
        }

        LoadArtAssets();
        BuildTopLeftEconomyBar();
        BuildCenterCommandDeck();
        CleanUpLegacyClutterAndStylePause();
    }

    private void CleanUpLegacyClutterAndStylePause()
    {
        if (rootCanvas == null) return;

        // 1. Style PausePanel cleanly with high-contrast parchment text so it never looks muddy or dark
        Transform pause = FindChildRecursive(rootCanvas.transform, "PausePanel");
        if (pause != null)
        {
            Image pImg = pause.GetComponent<Image>();
            if (pImg != null) pImg.color = MinAgePalette.SlateNavyPanel;
            Outline pOut = pause.GetComponent<Outline>();
            if (pOut == null) pOut = pause.gameObject.AddComponent<Outline>();
            pOut.effectColor = MinAgePalette.BrightGold;
            pOut.effectDistance = new Vector2(2f, -2f);

            foreach (TMP_Text t in pause.GetComponentsInChildren<TMP_Text>(true))
                t.color = MinAgePalette.ParchmentText;
            foreach (Button b in pause.GetComponentsInChildren<Button>(true))
            {
                Image bi = b.GetComponent<Image>();
                if (bi != null)
                    bi.color = b.name.ToLower().Contains("quit") ? new Color(0.52f, 0.14f, 0.14f, 0.96f) : AoE4HUDThemer.DeepNavyButton;
                Outline bo = b.GetComponent<Outline>();
                if (bo == null) bo = b.gameObject.AddComponent<Outline>();
                bo.effectColor = MinAgePalette.RoyalGold;
                bo.effectDistance = new Vector2(1.4f, -1.4f);
            }
        }

        // 2. Fix BuildingInfoUI & UnitInfoPanel text contrast + hide stale placeholder 'New Text' labels
        foreach (string panelName in new[] { "UnitInfoPanel", "BuildingInfoUI ", "ResourceInfoPanel" })
        {
            Transform p = FindChildRecursive(rootCanvas.transform, panelName);
            if (p == null) continue;
            Image img = p.GetComponent<Image>();
            if (img != null) img.color = MinAgePalette.SlateNavyBg;
            foreach (TMP_Text t in p.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.text == "New Text") t.text = "";
                if (t.color.r < 0.35f && t.color.g < 0.35f && t.color.b < 0.35f)
                    t.color = MinAgePalette.ParchmentText;
            }
            foreach (Button b in p.GetComponentsInChildren<Button>(true))
            {
                Image bi = b.GetComponent<Image>();
                if (bi != null && bi.color.r > 0.85f && bi.color.g > 0.85f && bi.color.b > 0.85f)
                    bi.color = AoE4HUDThemer.DeepNavyButton;
                TMP_Text bt = b.GetComponentInChildren<TMP_Text>(true);
                if (bt != null) bt.color = MinAgePalette.ParchmentText;
            }
        }

        // 3. Remove duplicate plain-text Food/Wood/Gold/Pop strip in LeftZone and give Minimap a crisp gold frame
        Transform leftZone = FindChildRecursive(rootCanvas.transform, "LeftZone");
        if (leftZone != null)
        {
            Transform oldRes = leftZone.Find("Resource");
            if (oldRes != null) oldRes.gameObject.SetActive(false);

            Transform minimap = FindChildRecursive(leftZone, "MinimapDisplay ");
            if (minimap != null)
            {
                RectTransform mrt = minimap.GetComponent<RectTransform>();
                if (mrt != null)
                {
                    mrt.anchorMin = new Vector2(0.04f, 0.04f);
                    mrt.anchorMax = new Vector2(0.96f, 0.96f);
                    mrt.offsetMin = Vector2.zero;
                    mrt.offsetMax = Vector2.zero;
                }
            }
        }

        // 4. Keep stray empty training text objects clean until actually training
        foreach (string tn in new[] { "Training Status Text", "Training Status Text (1)", "Training Queue Text", "Training Queue Text (1)" })
        {
            Transform tr = rootCanvas.transform.Find(tn);
            if (tr != null)
            {
                TMP_Text tt = tr.GetComponent<TMP_Text>();
                if (tt != null && tt.text == "New Text") tt.text = "";
            }
        }
    }

    private void BuildTopLeftEconomyBar()
    {
        if (econBar != null || rootCanvas == null) return;
        Transform existing = rootCanvas.transform.Find("AoE4_EconomyStrip");
        if (existing != null) { econBar = existing.gameObject; return; }

        econBar = new GameObject("AoE4_EconomyStrip", typeof(RectTransform), typeof(Image), typeof(Outline));
        econBar.transform.SetParent(rootCanvas.transform, false);

        RectTransform rt = econBar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(392f, 42f);
        rt.anchoredPosition = new Vector2(8f, -6f);

        econBar.GetComponent<Image>().color = MinAgePalette.SlateNavyPanel;
        Outline o = econBar.GetComponent<Outline>();
        o.effectColor = MinAgePalette.RoyalGold;
        o.effectDistance = new Vector2(1.8f, -1.8f);
        SelectionManager.RegisterBlockingPanel(rt);

        foodValText = AddResourcePill(econBar.transform, "FoodPill", texFood, "500", 6f,   new Color(0.95f, 0.84f, 0.45f));
        woodValText = AddResourcePill(econBar.transform, "WoodPill", texWood, "500", 86f,  new Color(0.84f, 0.68f, 0.46f));
        goldValText = AddResourcePill(econBar.transform, "GoldPill", texGold, "300", 166f, new Color(1.00f, 0.85f, 0.30f));
        popValText  = AddResourcePill(econBar.transform, "PopPill",  texPop,  "5/20", 246f, MinAgePalette.ParchmentText);

        GameObject clk = new GameObject("MatchClock", typeof(RectTransform), typeof(TextMeshProUGUI));
        clk.transform.SetParent(econBar.transform, false);
        RectTransform crt = clk.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(1f, 0.5f); crt.anchorMax = new Vector2(1f, 0.5f);
        crt.pivot = new Vector2(1f, 0.5f);
        crt.sizeDelta = new Vector2(56f, 28f);
        crt.anchoredPosition = new Vector2(-6f, 0f);
        clockText = clk.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) clockText.font = sharedFont;
        clockText.fontSize = 12.5f;
        clockText.fontStyle = FontStyles.Bold;
        clockText.alignment = TextAlignmentOptions.Right;
        clockText.color = MinAgePalette.MutedParchment;
        clockText.text = "00:00";
    }

    private TMP_Text AddResourcePill(Transform parent, string name, Texture2D iconTex, string initial, float xPos, Color numColor)
    {
        GameObject pill = new GameObject(name, typeof(RectTransform));
        pill.transform.SetParent(parent, false);
        RectTransform prt = pill.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0f, 0.5f); prt.anchorMax = new Vector2(0f, 0.5f);
        prt.pivot = new Vector2(0f, 0.5f);
        prt.sizeDelta = new Vector2(78f, 32f);
        prt.anchoredPosition = new Vector2(xPos, 0f);

        GameObject ic = new GameObject("Icon", typeof(RectTransform), typeof(RawImage), typeof(Outline));
        ic.transform.SetParent(pill.transform, false);
        RectTransform irt = ic.GetComponent<RectTransform>();
        irt.anchorMin = new Vector2(0f, 0.5f); irt.anchorMax = new Vector2(0f, 0.5f);
        irt.pivot = new Vector2(0f, 0.5f);
        irt.sizeDelta = new Vector2(28f, 28f);
        irt.anchoredPosition = new Vector2(0f, 0f);
        RawImage ri = ic.GetComponent<RawImage>();
        ri.texture = iconTex;
        ri.color = iconTex != null ? Color.white : numColor;
        Outline io = ic.GetComponent<Outline>();
        io.effectColor = MinAgePalette.RoyalGold;
        io.effectDistance = new Vector2(1f, -1f);

        GameObject txt = new GameObject("Val", typeof(RectTransform), typeof(TextMeshProUGUI));
        txt.transform.SetParent(pill.transform, false);
        RectTransform trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0.5f); trt.anchorMax = new Vector2(1f, 0.5f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.offsetMin = new Vector2(32f, -14f);
        trt.offsetMax = new Vector2(0f, 14f);
        TMP_Text tmp = txt.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) tmp.font = sharedFont;
        tmp.fontSize = 13f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.color = numColor;
        tmp.text = initial;
        return tmp;
    }

    private void BuildCenterCommandDeck()
    {
        if (centerDeck != null || rootCanvas == null) return;
        centerZoneRef = FindChildRecursive(rootCanvas.transform, "CenterZone");
        if (centerZoneRef == null) return;

        Transform existing = centerZoneRef.Find("AoE4_RoyalCommandDeck");
        if (existing != null) { centerDeck = existing.gameObject; return; }

        centerDeck = new GameObject("AoE4_RoyalCommandDeck", typeof(RectTransform));
        centerDeck.transform.SetParent(centerZoneRef, false);
        centerDeck.transform.SetAsFirstSibling();

        RectTransform drt = centerDeck.GetComponent<RectTransform>();
        drt.anchorMin = Vector2.zero;
        drt.anchorMax = Vector2.one;
        drt.offsetMin = new Vector2(10f, 8f);
        drt.offsetMax = new Vector2(-10f, -8f);

        GameObject portFrame = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
        portFrame.transform.SetParent(centerDeck.transform, false);
        RectTransform pfrt = portFrame.GetComponent<RectTransform>();
        pfrt.anchorMin = new Vector2(0f, 0.5f); pfrt.anchorMax = new Vector2(0f, 0.5f);
        pfrt.pivot = new Vector2(0f, 0.5f);
        pfrt.sizeDelta = new Vector2(102f, 102f);
        pfrt.anchoredPosition = new Vector2(6f, 0f);
        portFrame.GetComponent<Image>().color = MinAgePalette.SlateNavyBg;
        Outline pfo = portFrame.GetComponent<Outline>();
        pfo.effectColor = MinAgePalette.BrightGold;
        pfo.effectDistance = new Vector2(2f, -2f);

        GameObject portImgObj = new GameObject("PortraitArt", typeof(RectTransform), typeof(RawImage));
        portImgObj.transform.SetParent(portFrame.transform, false);
        RectTransform pirt = portImgObj.GetComponent<RectTransform>();
        pirt.anchorMin = Vector2.zero; pirt.anchorMax = Vector2.one;
        pirt.offsetMin = new Vector2(3f, 3f); pirt.offsetMax = new Vector2(-3f, -3f);
        portraitRaw = portImgObj.GetComponent<RawImage>();
        portraitRaw.texture = texPortTC;
        portraitRaw.color = texPortTC != null ? Color.white : MinAgePalette.SlateNavyPanel;

        GameObject infoBox = new GameObject("SelectionSummary", typeof(RectTransform));
        infoBox.transform.SetParent(centerDeck.transform, false);
        RectTransform ibrt = infoBox.GetComponent<RectTransform>();
        ibrt.anchorMin = new Vector2(0f, 0f); ibrt.anchorMax = new Vector2(0.55f, 1f);
        ibrt.offsetMin = new Vector2(120f, 6f);
        ibrt.offsetMax = new Vector2(-10f, -6f);

        selectionTitleText = CreateDeckText(infoBox.transform, "Title", 14.5f, FontStyles.Bold,   MinAgePalette.BrightGold,     new Vector2(0f, 0.68f), new Vector2(1f, 1f));
        selectionSubText   = CreateDeckText(infoBox.transform, "Sub",   11f,   FontStyles.Normal, MinAgePalette.ParchmentText,  new Vector2(0f, 0.28f), new Vector2(1f, 0.68f));
        armySummaryText    = CreateDeckText(infoBox.transform, "Army",  11f,   FontStyles.Bold,   MinAgePalette.MutedParchment, new Vector2(0f, 0f),    new Vector2(1f, 0.28f));

        GameObject cmdGrid = new GameObject("QuickCommandGrid", typeof(RectTransform));
        cmdGrid.transform.SetParent(centerDeck.transform, false);
        RectTransform cgrt = cmdGrid.GetComponent<RectTransform>();
        cgrt.anchorMin = new Vector2(0.58f, 0.08f);
        cgrt.anchorMax = new Vector2(0.99f, 0.92f);
        cgrt.offsetMin = Vector2.zero;
        cgrt.offsetMax = Vector2.zero;

        AddQuickCmdButton(cmdGrid.transform, "TOWN CENTER [H]", new Vector2(0f, 0.53f), new Vector2(0.48f, 1f), SelectTownCenter);
        AddQuickCmdButton(cmdGrid.transform, "SCOUT [F1]",      new Vector2(0.52f, 0.53f), new Vector2(1f, 1f), SelectScoutCavalry);
        AddQuickCmdButton(cmdGrid.transform, "IDLE VILL [.]",   new Vector2(0f, 0f), new Vector2(0.48f, 0.47f), () => AoE4HUDThemer.Instance?.SelectNextIdleVillager());
        AddQuickCmdButton(cmdGrid.transform, "SELECT ARMY",     new Vector2(0.52f, 0f), new Vector2(1f, 0.47f), SelectAllMilitary);
    }

    private TMP_Text CreateDeckText(Transform parent, string name, float size, FontStyles style, Color col, Vector2 amin, Vector2 amax)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = amin; rt.anchorMax = amax;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        TMP_Text t = obj.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) t.font = sharedFont;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = col;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.enableWordWrapping = true;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.enableAutoSizing = true;
        t.fontSizeMin = 9f;
        t.fontSizeMax = size;
        return t;
    }

    private void AddQuickCmdButton(Transform parent, string label, Vector2 amin, Vector2 amax, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject("Cmd_" + label, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = amin; rt.anchorMax = amax;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        Image img = btnObj.GetComponent<Image>();
        img.color = AoE4HUDThemer.DeepNavyButton;
        Outline o = btnObj.GetComponent<Outline>();
        o.effectColor = MinAgePalette.RoyalGold;
        o.effectDistance = new Vector2(1.4f, -1.4f);

        Button b = btnObj.GetComponent<Button>();
        b.onClick.AddListener(() => { AudioManager.Instance?.PlayUIClick(); onClick?.Invoke(); });

        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform trt = txtObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(4f, 2f); trt.offsetMax = new Vector2(-4f, -2f);
        TMP_Text t = txtObj.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) t.font = sharedFont;
        t.text = label;
        t.fontSize = 11.5f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = MinAgePalette.ParchmentText;
        t.enableAutoSizing = true;
        t.fontSizeMin = 9f;
        t.fontSizeMax = 12f;
    }

    private void RefreshEconomyBar()
    {
        if (econBar == null) return;
        int food = 0, wood = 0, gold = 0, pop = 0, maxPop = 20;

        if (Mirror.NetworkClient.active && NetworkedPlayer.LocalInstance != null)
        {
            food = NetworkedPlayer.LocalInstance.Food;
            wood = NetworkedPlayer.LocalInstance.Wood;
            gold = NetworkedPlayer.LocalInstance.Gold;
            pop = NetworkedPlayer.LocalInstance.CurrentPopulation;
            maxPop = NetworkedPlayer.LocalInstance.MaxPopulation;
        }
        else if (ResourceManager.Instance != null)
        {
            food = ResourceManager.Instance.Food;
            wood = ResourceManager.Instance.Wood;
            gold = ResourceManager.Instance.Gold;
            pop = ResourceManager.Instance.CurrentPopulation;
            maxPop = ResourceManager.Instance.MaxPopulation;
        }

        if (foodValText != null) foodValText.text = food.ToString();
        if (woodValText != null) woodValText.text = wood.ToString();
        if (goldValText != null) goldValText.text = gold.ToString();
        if (popValText  != null) popValText.text  = $"{pop}/{maxPop}";

        if (clockText != null)
        {
            int mins = Mathf.FloorToInt(matchSeconds / 60f);
            int secs = Mathf.FloorToInt(matchSeconds % 60f);
            clockText.text = $"{mins:00}:{secs:00}";
        }
    }

    private void RefreshCenterCommandDeck()
    {
        if (centerDeck == null) return;

        int villCount = 0, idleVill = 0, infCount = 0, cavCount = 0;
        var allUnits = UnitSelectionManager.Instance?.allUnitsList;
        if (allUnits != null)
        {
            for (int i = 0; i < allUnits.Count; i++)
            {
                Unit u = allUnits[i];
                if (u == null || u.IsDead || u.OwnerPlayerId != PlayerColorManager.LocalPlayerIndex) continue;
                if (u is Villager v) { villCount++; if (v.IsIdle) idleVill++; }
                else if (u is Cavalry) cavCount++;
                else infCount++;
            }
        }

        if (portraitRaw != null && texPortTC != null) portraitRaw.texture = texPortTC;
        selectionTitleText.text = $"ROYAL KINGDOM  -  {AoE4HUDThemer.GetCurrentAgeDisplay()}";
        selectionSubText.text = "Select a Villager to gather directly from resources or build Houses (+10 Pop).";
        armySummaryText.text = $"<color=#E5C158>VILLAGERS:</color> {villCount} ({idleVill} idle)   <color=#E5C158>INFANTRY:</color> {infCount}   <color=#E5C158>CAVALRY:</color> {cavCount}";
    }

    private void SelectTownCenter()
    {
        HomeSite[] homes = FindObjectsOfType<HomeSite>();
        for (int i = 0; i < homes.Length; i++)
        {
            if (homes[i] != null && homes[i].OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
            {
                FindObjectOfType<RTSCamera>()?.FocusWorldPoint(homes[i].transform.position, snap: false);
                GameUI.Instance?.ShowBuildingUI(homes[i]);
                BuildingInfoUI.Instance?.Show(homes[i]);
                return;
            }
        }
    }

    private void SelectScoutCavalry()
    {
        var all = UnitSelectionManager.Instance?.allUnitsList;
        if (all == null) return;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is Cavalry c && !c.IsDead && c.OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
            {
                SelectionManager.Instance?.SelectSingleUnit(c);
                FindObjectOfType<RTSCamera>()?.FocusWorldPoint(c.transform.position, snap: false);
                return;
            }
        }
    }

    private void SelectAllMilitary()
    {
        var all = UnitSelectionManager.Instance?.allUnitsList;
        if (all == null) return;
        List<Unit> mil = new List<Unit>();
        for (int i = 0; i < all.Count; i++)
        {
            Unit u = all[i];
            if (u != null && !u.IsDead && u.OwnerPlayerId == PlayerColorManager.LocalPlayerIndex && !(u is Villager))
                mil.Add(u);
        }
        if (mil.Count > 0)
        {
            SelectionManager.Instance?.SelectSingleUnit(mil[0]);
            FindObjectOfType<RTSCamera>()?.FocusWorldPoint(mil[0].transform.position, snap: false);
        }
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name.Equals(targetName, System.StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }
}
