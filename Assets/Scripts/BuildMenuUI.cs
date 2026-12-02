using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Shows build menu when a Villager is selected.
/// Upgraded with AoE4-style hotkeys ([Q], [W], [E], [R], [T], [Y], [U]),
/// hotkey badge displays, and stone wall placement hints.
/// </summary>
public class BuildMenuUI : MonoBehaviour
{
    public static BuildMenuUI Instance { get; private set; }

    [Header("Panel")]
    [SerializeField] private GameObject buildPanel;
    [SerializeField] private Button     closeButton;

    [Header("Building Entries")]
    [SerializeField] private BuildEntry[] buildings;

    [Header("Tooltip (assign a panel in the Canvas)")]
    [SerializeField] private GameObject tooltipPanel;
    [SerializeField] private TMP_Text   tooltipNameText;
    [SerializeField] private TMP_Text   tooltipCostText;
    [SerializeField] private TMP_Text   tooltipDescText;

    [Header("Build Buttons (same order as Buildings array)")]
    [SerializeField] private Button[] buildButtons;

    // Hotkey definitions for build actions
    private static readonly KeyCode[] BUILD_HOTKEYS = new KeyCode[]
    {
        KeyCode.Q, KeyCode.W, KeyCode.E, KeyCode.R, KeyCode.T, KeyCode.Y, KeyCode.U, KeyCode.I
    };

    [System.Serializable]
    public class BuildEntry
    {
        public string      buildingName;
        public GameObject  buildingPrefab;
        public GameObject  constructionSitePrefab;
        public Material    ghostMaterial;
        public float       buildTime    = 10f;
        public int         costFood     = 0;
        public int         costWood     = 50;
        public int         costGold     = 0;
        public Sprite      icon;
        [TextArea(1, 3)]
        public string description = "";
    }

    private struct ButtonVisualState
    {
        public Image buttonImage;
        public Color originalImageColor;
        public TMP_Text[] texts;
        public Color[] originalTextColors;
        public Text[] legacyTexts;
    }
    private ButtonVisualState[] buttonVisuals;

    public static BuildEntry[] AllEntries => Instance != null ? Instance.buildings : null;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        closeButton?.onClick.AddListener(Hide);
        buildPanel?.SetActive(false);
        tooltipPanel?.SetActive(false);
        SelectionManager.RegisterBlockingPanel(buildPanel?.GetComponent<RectTransform>());
    }

    private void Start()
    {
        EnsureHouseBuildOption();

        // Style BuildPanel, fix 4x2 GridLayoutGroup so all 8 buildings (including House!) fit cleanly
        StyleBuildPanelUI();

        // Cache visual states and listeners for build buttons
        if (buildButtons != null && buildButtons.Length > 0)
        {
            buttonVisuals = new ButtonVisualState[buildButtons.Length];

            for (int i = 0; i < buildButtons.Length && i < buildings.Length; i++)
            {
                if (buildButtons[i] == null) continue;
                int idx = i;

                Image bImg = buildButtons[i].GetComponent<Image>();
                if (bImg != null) bImg.color = AoE4HUDThemer.DeepNavyButton;
                Outline bOut = buildButtons[i].GetComponent<Outline>();
                if (bOut == null) bOut = buildButtons[i].gameObject.AddComponent<Outline>();
                bOut.effectColor = MinAgePalette.RoyalGold;
                bOut.effectDistance = new Vector2(1.4f, -1.4f);

                buttonVisuals[i].buttonImage = bImg;
                buttonVisuals[i].originalImageColor = AoE4HUDThemer.DeepNavyButton;

                buttonVisuals[i].texts = buildButtons[i].GetComponentsInChildren<TMP_Text>(true);
                buttonVisuals[i].legacyTexts = buildButtons[i].GetComponentsInChildren<Text>(true);

                string keyStr = i < BUILD_HOTKEYS.Length ? $"[{BUILD_HOTKEYS[i]}]" : "";
                string bTitle = !string.IsNullOrEmpty(buildings[i].buildingName) ? buildings[i].buildingName : buildButtons[i].name;
                string costShort = BuildShortCost(buildings[i]);
                bool isHouse = bTitle.IndexOf("House", System.StringComparison.OrdinalIgnoreCase) >= 0;
                string extraTag = isHouse ? " +10P" : "";

                // Clean readable AoE4 label + hotkey + cost badge (supports BOTH TMP_Text and legacy UI.Text!)
                if (buttonVisuals[i].texts != null && buttonVisuals[i].texts.Length > 0)
                {
                    TMP_Text label = buttonVisuals[i].texts[0];
                    if (label != null)
                    {
                        label.text = $"<color=#F5D36C><b>{keyStr}</b></color> <b>{bTitle}</b>\n<size=78%><color=#D8CCB2>{costShort}{extraTag}</color></size>";
                        label.color = MinAgePalette.ParchmentText;
                        label.enableAutoSizing = true;
                        label.fontSizeMin = 9f;
                        label.fontSizeMax = 13f;
                        label.alignment = TextAlignmentOptions.Center;
                        label.raycastTarget = false;
                    }
                    buttonVisuals[i].originalTextColors = new Color[buttonVisuals[i].texts.Length];
                    for (int t = 0; t < buttonVisuals[i].texts.Length; t++)
                    {
                        if (buttonVisuals[i].texts[t] != null)
                            buttonVisuals[i].originalTextColors[t] = MinAgePalette.ParchmentText;
                    }
                }
                if (buttonVisuals[i].legacyTexts != null && buttonVisuals[i].legacyTexts.Length > 0)
                {
                    for (int t = 0; t < buttonVisuals[i].legacyTexts.Length; t++)
                    {
                        Text lt = buttonVisuals[i].legacyTexts[t];
                        if (lt == null) continue;
                        if (t == 0)
                        {
                            lt.supportRichText = true;
                            lt.text = $"<color=#F5D36C><b>{keyStr}</b></color> <b>{bTitle}</b>\n<color=#D8CCB2>{costShort}{extraTag}</color>";
                            lt.resizeTextForBestFit = true;
                            lt.resizeTextMinSize = 8;
                            lt.resizeTextMaxSize = 13;
                            lt.alignment = TextAnchor.MiddleCenter;
                            lt.horizontalOverflow = HorizontalWrapMode.Wrap;
                            lt.verticalOverflow = VerticalWrapMode.Truncate;
                        }
                        lt.color = MinAgePalette.ParchmentText;
                        lt.raycastTarget = false;
                    }
                }

                // Click listener
                buildButtons[i].onClick.AddListener(() => OnBuildButtonClicked(idx));

                // Hover tooltips
                var trigger = buildButtons[i].gameObject
                                .AddComponent<UnityEngine.EventSystems.EventTrigger>();

                var enter = new UnityEngine.EventSystems.EventTrigger.Entry
                    { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enter.callback.AddListener((_) => ShowBuildTooltip(idx));
                trigger.triggers.Add(enter);

                var exit = new UnityEngine.EventSystems.EventTrigger.Entry
                    { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                exit.callback.AddListener((_) => HideBuildTooltip());
                trigger.triggers.Add(exit);
            }
        }
    }

    private static string BuildShortCost(BuildEntry e)
    {
        if (e == null) return "";
        var list = new System.Collections.Generic.List<string>();
        if (e.costWood > 0) list.Add($"{e.costWood}W");
        if (e.costFood > 0) list.Add($"{e.costFood}F");
        if (e.costGold > 0) list.Add($"{e.costGold}G");
        return list.Count > 0 ? string.Join(" ", list) : "Free";
    }

    private void StyleBuildPanelUI()
    {
        if (buildPanel == null) return;
        Image pImg = buildPanel.GetComponent<Image>();
        if (pImg != null) pImg.color = MinAgePalette.SlateNavyBg;
        Outline pOut = buildPanel.GetComponent<Outline>();
        if (pOut == null) pOut = buildPanel.AddComponent<Outline>();
        pOut.effectColor = MinAgePalette.RoyalGold;
        pOut.effectDistance = new Vector2(1.8f, -1.8f);

        // Move close button out of GridLayoutGroup into top-right corner so ALL 8 buildings fit cleanly in 4x2!
        if (closeButton != null)
        {
            LayoutElement le = closeButton.GetComponent<LayoutElement>();
            if (le == null) le = closeButton.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            RectTransform crt = closeButton.GetComponent<RectTransform>();
            if (crt != null)
            {
                crt.anchorMin = new Vector2(1f, 1f);
                crt.anchorMax = new Vector2(1f, 1f);
                crt.pivot = new Vector2(1f, 1f);
                crt.sizeDelta = new Vector2(22f, 22f);
                crt.anchoredPosition = new Vector2(-4f, -4f);
            }

            Image cImg = closeButton.GetComponent<Image>();
            if (cImg != null) cImg.color = new Color(0.55f, 0.14f, 0.14f, 0.96f);
            TMP_Text ct = closeButton.GetComponentInChildren<TMP_Text>(true);
            if (ct != null) { ct.text = "X"; ct.color = MinAgePalette.ParchmentText; ct.fontSize = 12f; }
            Text clt = closeButton.GetComponentInChildren<Text>(true);
            if (clt != null) { clt.text = "X"; clt.color = MinAgePalette.ParchmentText; clt.fontSize = 12; }
            closeButton.transform.SetAsLastSibling();
        }

        // Configure GridLayoutGroup so 4 columns x 2 rows = 8 big crisp build cards (incl. House!) fit with zero clipping
        GridLayoutGroup grid = buildPanel.GetComponentInChildren<GridLayoutGroup>(true);
        if (grid != null)
        {
            RectTransform grt = grid.GetComponent<RectTransform>();
            float w = grt != null && grt.rect.width > 100f ? grt.rect.width : 360f;
            float h = grt != null && grt.rect.height > 80f ? grt.rect.height : 168f;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.padding = new RectOffset(8, 8, 28, 8);
            grid.spacing = new Vector2(6f, 6f);
            float cellW = Mathf.Max(68f, (w - 16f - 18f) / 4f);
            float cellH = Mathf.Max(52f, (h - 36f - 6f) / 2f);
            grid.cellSize = new Vector2(cellW, cellH);
            grid.childAlignment = TextAnchor.MiddleCenter;

            // Add crisp "BUILD STRUCTURES" header label inside top bar if not already present
            if (buildPanel.transform.Find("AoE4_BuildHeader") == null)
            {
                GameObject hdr = new GameObject("AoE4_BuildHeader", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
                hdr.transform.SetParent(buildPanel.transform, false);
                hdr.GetComponent<LayoutElement>().ignoreLayout = true;
                RectTransform hrt = hdr.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0f, 1f);
                hrt.anchorMax = new Vector2(1f, 1f);
                hrt.pivot = new Vector2(0.5f, 1f);
                hrt.anchoredPosition = new Vector2(-10f, -4f);
                hrt.sizeDelta = new Vector2(-28f, 20f);
                TMP_Text ht = hdr.GetComponent<TextMeshProUGUI>();
                string lastKey = (buildings != null && buildings.Length > 0 && buildings.Length <= BUILD_HOTKEYS.Length)
                    ? BUILD_HOTKEYS[buildings.Length - 1].ToString() : "U";
                ht.text = $"<b>BUILD STRUCTURES</b>  <color=#C8BCA4><size=85%>([Q]-[{lastKey}])</size></color>";
                ht.fontSize = 11.5f;
                ht.color = MinAgePalette.BrightGold;
                ht.alignment = TextAlignmentOptions.MidlineLeft;
                ht.raycastTarget = false;
            }
        }
    }

    /// <summary>
    /// Guarantees villagers can always build a medieval House (+10 Max Population, 50 Wood)
    /// even if the scene wasn't manually configured with a House button yet.
    /// </summary>
    private void EnsureHouseBuildOption()
    {
        if (buildings == null) buildings = new BuildEntry[0];
        for (int i = 0; i < buildings.Length; i++)
        {
            if (buildings[i] != null && buildings[i].buildingName != null &&
                buildings[i].buildingName.IndexOf("House", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return; // Already present!
        }

        GameObject housePrefab = Resources.Load<GameObject>("Prefabs/House");
        if (housePrefab == null)
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go != null && !go.scene.IsValid() && go.GetComponent<House>() != null)
                { housePrefab = go; break; }
            }
        }
        if (housePrefab == null || buildPanel == null) return;

        // Reuse existing ConstructionSite prefab & ghost material from first building entry
        GameObject csPrefab = buildings.Length > 0 ? buildings[0].constructionSitePrefab : null;
        Material ghostMat = buildings.Length > 0 ? buildings[0].ghostMaterial : null;

        BuildEntry houseEntry = new BuildEntry
        {
            buildingName = "House",
            buildingPrefab = housePrefab,
            constructionSitePrefab = csPrefab,
            ghostMaterial = ghostMat,
            buildTime = 6f,
            costFood = 0,
            costWood = 50,
            costGold = 0,
            description = "Medieval cottage. Increases Maximum Population by +10!"
        };

        // Append House entry to buildings[]
        var bList = new System.Collections.Generic.List<BuildEntry>(buildings) { houseEntry };
        buildings = bList.ToArray();

        // Clone an existing build button inside buildPanel so layout matches GridLayoutGroup automatically
        Button templateBtn = (buildButtons != null && buildButtons.Length > 0) ? buildButtons[0] : null;
        if (templateBtn != null)
        {
            GameObject newBtnObj = Instantiate(templateBtn.gameObject, templateBtn.transform.parent);
            newBtnObj.name = "Button_House";
            // Place before CloseButton if CloseButton is last
            if (closeButton != null && closeButton.transform.parent == newBtnObj.transform.parent)
                newBtnObj.transform.SetSiblingIndex(Mathf.Max(0, closeButton.transform.GetSiblingIndex()));

            Button newBtn = newBtnObj.GetComponent<Button>();
            newBtn.onClick.RemoveAllListeners();
            var oldTrigger = newBtnObj.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (oldTrigger != null) Destroy(oldTrigger);

            var btnList = new System.Collections.Generic.List<Button>(buildButtons) { newBtn };
            buildButtons = btnList.ToArray();
        }
    }

    private void Update()
    {
        if (buildPanel != null && buildPanel.activeSelf)
        {
            UpdateAffordabilityUI();
            HandleBuildHotkeys();
        }
    }

    private void HandleBuildHotkeys()
    {
        // Guard against typing in input fields
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null &&
            UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null)
        {
            return;
        }

        if (buildButtons == null || buildings == null) return;

        for (int i = 0; i < BUILD_HOTKEYS.Length && i < buildButtons.Length && i < buildings.Length; i++)
        {
            if (buildButtons[i] == null || !buildButtons[i].gameObject.activeSelf) continue;

            if (Input.GetKeyDown(BUILD_HOTKEYS[i]))
            {
                OnBuildButtonClicked(i);
                break;
            }
        }
    }

    private void UpdateBuildGridSizing()
    {
        if (buildPanel == null) return;
        GridLayoutGroup grid = buildPanel.GetComponentInChildren<GridLayoutGroup>(true);
        if (grid == null) return;

        RectTransform grt = grid.GetComponent<RectTransform>();
        if (grt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(grt);
        float w = (grt != null && grt.rect.width > 120f) ? grt.rect.width : 360f;
        float h = (grt != null && grt.rect.height > 80f) ? grt.rect.height : 168f;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        grid.padding = new RectOffset(8, 8, 28, 8);
        grid.spacing = new Vector2(6f, 6f);
        float cellW = Mathf.Max(68f, (w - 16f - 18f) / 4f);
        float cellH = Mathf.Max(50f, (h - 36f - 6f) / 2f);
        grid.cellSize = new Vector2(cellW, cellH);
        grid.childAlignment = TextAnchor.MiddleCenter;
    }

    public void Show()
    {
        buildPanel?.SetActive(true);
        UpdateBuildGridSizing();
        UpdateAffordabilityUI();
    }

    public void Hide()
    {
        buildPanel?.SetActive(false);
        HideBuildTooltip();
    }

    /// <summary>Checks whether local player can afford this building without spending resources.</summary>
    public bool CanAfford(BuildEntry entry)
    {
        if (entry == null) return false;

        if (Mirror.NetworkClient.active && NetworkedPlayer.LocalInstance != null)
        {
            return NetworkedPlayer.LocalInstance.Food >= entry.costFood &&
                   NetworkedPlayer.LocalInstance.Wood >= entry.costWood &&
                   NetworkedPlayer.LocalInstance.Gold >= entry.costGold;
        }

        if (ResourceManager.Instance != null)
        {
            return ResourceManager.Instance.Food >= entry.costFood &&
                   ResourceManager.Instance.Wood >= entry.costWood &&
                   ResourceManager.Instance.Gold >= entry.costGold;
        }

        return false;
    }

    public void OnBuildButtonClicked(int index)
    {
        if (index < 0 || index >= buildings.Length) return;
        BuildEntry entry = buildings[index];

        // Only check affordability - DO NOT spend resources here!
        if (!CanAfford(entry))
        {
            Debug.Log($"[BuildMenu] Not enough resources for {entry.buildingName}.");
            AudioManager.Instance?.PlayUIError();
            return;
        }

        if (entry.buildingName != null && entry.buildingName.IndexOf("Wall", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            Debug.Log("[BuildMenu] Wall selected: Click & Drag on ground to build a connected Stone Wall line.");
        }

        BuildingPlacer.Instance?.StartPlacing(
            entry.buildingPrefab,
            entry.constructionSitePrefab,
            entry.buildTime,
            entry.ghostMaterial,
            entry.costFood, entry.costWood, entry.costGold);

        Hide();
    }

    /// <summary>Updates button visuals to reflect whether each building can currently be afforded.</summary>
    private void UpdateAffordabilityUI()
    {
        if (buttonVisuals == null || buildings == null) return;

        for (int i = 0; i < buttonVisuals.Length && i < buildings.Length; i++)
        {
            if (buildButtons[i] == null) continue;

            bool affordable = CanAfford(buildings[i]);

            // Dim or restore button background image
            if (buttonVisuals[i].buttonImage != null)
            {
                Color orig = buttonVisuals[i].originalImageColor;
                buttonVisuals[i].buttonImage.color = affordable
                    ? orig
                    : new Color(orig.r * 0.5f, orig.g * 0.5f, orig.b * 0.5f, orig.a * 0.65f);
            }

            // Tint cost / label text red if unaffordable (supports BOTH TMP_Text and legacy UI.Text!)
            if (buttonVisuals[i].texts != null)
            {
                for (int t = 0; t < buttonVisuals[i].texts.Length; t++)
                {
                    TMP_Text txt = buttonVisuals[i].texts[t];
                    if (txt == null) continue;
                    Color origText = (buttonVisuals[i].originalTextColors != null && t < buttonVisuals[i].originalTextColors.Length)
                        ? buttonVisuals[i].originalTextColors[t]
                        : MinAgePalette.ParchmentText;

                    txt.color = affordable ? origText : new Color(1f, 0.40f, 0.40f, 0.90f);
                }
            }
            if (buttonVisuals[i].legacyTexts != null)
            {
                for (int t = 0; t < buttonVisuals[i].legacyTexts.Length; t++)
                {
                    Text lt = buttonVisuals[i].legacyTexts[t];
                    if (lt == null) continue;
                    lt.color = affordable ? MinAgePalette.ParchmentText : new Color(1f, 0.40f, 0.40f, 0.90f);
                }
            }
        }
    }

    // ── Build button tooltip ─────────────────────────────────────────────

    private void ShowBuildTooltip(int index)
    {
        if (index < 0 || index >= buildings.Length || tooltipPanel == null) return;
        BuildEntry e = buildings[index];

        string hotkeyPrefix = (index < BUILD_HOTKEYS.Length) ? $"[{BUILD_HOTKEYS[index]}] " : "";
        if (tooltipNameText) tooltipNameText.text = $"<color=#D4AF37>{hotkeyPrefix}</color>{e.buildingName}";

        var parts = new System.Collections.Generic.List<string>();
        if (e.costFood > 0) parts.Add($"Food: {e.costFood}");
        if (e.costWood > 0) parts.Add($"Wood: {e.costWood}");
        if (e.costGold > 0) parts.Add($"Gold: {e.costGold}");

        if (tooltipCostText)
        {
            tooltipCostText.text = parts.Count > 0 ? string.Join("  ", parts) : "Free";
            tooltipCostText.color = CanAfford(e) ? Color.white : new Color(1f, 0.35f, 0.35f);
        }

        string desc = e.description ?? "";
        if (e.buildingName != null && e.buildingName.IndexOf("Wall", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            desc += "\n<color=#D4AF37><b>Hint:</b> Click & Drag on ground to build a connected Stone Wall line</color>";
        }

        if (tooltipDescText) tooltipDescText.text = desc;

        tooltipPanel.SetActive(true);
    }

    private void HideBuildTooltip()
    {
        tooltipPanel?.SetActive(false);
    }

    /// <summary>Show only the first building entry (HomeSite) for Builder units.</summary>
    public void ShowForBuilder()
    {
        buildPanel?.SetActive(true);
        for (int i = 0; i < buildButtons.Length; i++)
            if (buildButtons[i] != null)
                buildButtons[i].gameObject.SetActive(i == 0); // only HomeSite (index 0)
        UpdateAffordabilityUI();
    }

    public void RestoreAllButtons()
    {
        for (int i = 0; i < buildButtons.Length; i++)
            if (buildButtons[i] != null)
                buildButtons[i].gameObject.SetActive(true);
        UpdateAffordabilityUI();
    }

    /// <summary>
    /// Clears the static Instance when this object dies.
    /// </summary>
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
