using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// UnitInfoUI — unit inspection panel with AoE4 Royal Slate-Navy & Burnished Gold styling,
/// providing rich unit class designations and tactical combat role summaries.
/// </summary>
public class UnitInfoUI : MonoBehaviour
{
    public static UnitInfoUI Instance { get; private set; }

    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button     closeButton;

    [Header("Single Unit")]
    [SerializeField] private GameObject singleGroup;
    [SerializeField] private TMP_Text   nameText;
    [SerializeField] private TMP_Text   typeText;
    [SerializeField] private TMP_Text   descriptionText;
    [SerializeField] private TMP_Text   healthText;
    [SerializeField] private Image      healthBarFill;
    [SerializeField] private TMP_Text   playerNameText;

    [Header("Multi Unit")]
    [SerializeField] private GameObject multiGroup;
    [SerializeField] private TMP_Text   totalCountText;
    [SerializeField] private Transform  typeListContainer;
    [SerializeField] private GameObject typeLinePrefab;
    [SerializeField] private UnityEngine.UI.RawImage portraitDisplay;

    private Unit             trackedUnit;
    private List<GameObject> typeLines = new List<GameObject>();
    private bool             layoutApplied = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
        if (panel != null) panel.SetActive(false);
        SelectionManager.RegisterBlockingPanel(panel?.GetComponent<RectTransform>());
    }

    private void Start()
    {
        ApplyCleanAoE4Layout();
    }

    private void ApplyCleanAoE4Layout()
    {
        if (layoutApplied || panel == null) return;
        layoutApplied = true;

        // Disable any legacy LayoutGroup / ContentSizeFitter on panel or singleGroup that shifts children off-screen
        foreach (var lg in panel.GetComponents<LayoutGroup>()) lg.enabled = false;
        foreach (var csf in panel.GetComponents<ContentSizeFitter>()) csf.enabled = false;

        // Expand UnitInfoPanel cleanly to fill CenterZone with unified AoE4 gold-trimmed slate styling
        RectTransform prt = panel.GetComponent<RectTransform>();
        if (prt != null)
        {
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.offsetMin = new Vector2(6f, 6f);
            prt.offsetMax = new Vector2(-6f, -6f);
            prt.localScale = Vector3.one;
        }
        Image bg = panel.GetComponent<Image>();
        if (bg != null) bg.color = MinAgePalette.SlateNavyBg;
        Outline pout = panel.GetComponent<Outline>();
        if (pout == null) pout = panel.AddComponent<Outline>();
        pout.effectColor = MinAgePalette.RoyalGold;
        pout.effectDistance = new Vector2(1.8f, -1.8f);

        // Pin Close 'X' neatly into top-right corner so it NEVER collides with title/subtitle
        if (closeButton != null)
        {
            closeButton.transform.SetParent(panel.transform, false);
            RectTransform crt = closeButton.GetComponent<RectTransform>();
            if (crt != null)
            {
                crt.anchorMin = new Vector2(1f, 1f);
                crt.anchorMax = new Vector2(1f, 1f);
                crt.pivot = new Vector2(1f, 1f);
                crt.sizeDelta = new Vector2(24f, 24f);
                crt.anchoredPosition = new Vector2(-6f, -6f);
            }
            Image cImg = closeButton.GetComponent<Image>();
            if (cImg != null) cImg.color = new Color(0.50f, 0.14f, 0.14f, 0.95f);
            TMP_Text ct = closeButton.GetComponentInChildren<TMP_Text>(true);
            if (ct != null) { ct.text = "X"; ct.color = MinAgePalette.ParchmentText; ct.fontSize = 13f; }
            closeButton.transform.SetAsLastSibling();
        }

        // Make singleGroup fill the panel cleanly (removing legacy LayoutGroups & offsetting)
        if (singleGroup != null)
        {
            foreach (var lg in singleGroup.GetComponents<LayoutGroup>()) lg.enabled = false;
            foreach (var csf in singleGroup.GetComponents<ContentSizeFitter>()) csf.enabled = false;

            singleGroup.transform.SetParent(panel.transform, false);
            RectTransform sgrt = singleGroup.GetComponent<RectTransform>();
            if (sgrt != null)
            {
                sgrt.anchorMin = Vector2.zero;
                sgrt.anchorMax = Vector2.one;
                sgrt.pivot = new Vector2(0.5f, 0.5f);
                sgrt.offsetMin = Vector2.zero;
                sgrt.offsetMax = Vector2.zero;
                sgrt.localScale = Vector3.one;
            }

            // Ensure crisp 116x116 Painterly Portrait Frame on the left of singleGroup
            if (portraitDisplay == null)
            {
                GameObject frame = new GameObject("AoE4_UnitPortraitFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
                frame.transform.SetParent(singleGroup.transform, false);
                RectTransform frt = frame.GetComponent<RectTransform>();
                frt.anchorMin = new Vector2(0f, 0.5f);
                frt.anchorMax = new Vector2(0f, 0.5f);
                frt.pivot = new Vector2(0f, 0.5f);
                frt.sizeDelta = new Vector2(118f, 118f);
                frt.anchoredPosition = new Vector2(14f, 0f);
                frame.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 1f);
                Outline fout = frame.GetComponent<Outline>();
                fout.effectColor = MinAgePalette.BrightGold;
                fout.effectDistance = new Vector2(2f, -2f);

                GameObject rawGo = new GameObject("PortraitRaw", typeof(RectTransform), typeof(RawImage));
                rawGo.transform.SetParent(frame.transform, false);
                RectTransform rrt = rawGo.GetComponent<RectTransform>();
                rrt.anchorMin = Vector2.zero;
                rrt.anchorMax = Vector2.one;
                rrt.offsetMin = new Vector2(3f, 3f);
                rrt.offsetMax = new Vector2(-3f, -3f);
                portraitDisplay = rawGo.GetComponent<RawImage>();
            }
            else
            {
                // Reparent & anchor pre-existing portraitDisplay cleanly to left of singleGroup!
                Transform pTarget = portraitDisplay.transform;
                pTarget.SetParent(singleGroup.transform, false);
                RectTransform prtImg = pTarget.GetComponent<RectTransform>();
                if (prtImg != null)
                {
                    prtImg.anchorMin = new Vector2(0f, 0.5f);
                    prtImg.anchorMax = new Vector2(0f, 0.5f);
                    prtImg.pivot = new Vector2(0f, 0.5f);
                    prtImg.sizeDelta = new Vector2(114f, 114f);
                    prtImg.anchoredPosition = new Vector2(14f, 0f);
                    prtImg.localScale = Vector3.one;
                }
                Outline fout = pTarget.GetComponent<Outline>();
                if (fout == null) fout = pTarget.gameObject.AddComponent<Outline>();
                fout.effectColor = MinAgePalette.BrightGold;
                fout.effectDistance = new Vector2(2f, -2f);
            }
        }

        Transform textParent = singleGroup != null ? singleGroup.transform : panel.transform;

        // Lay out all unit text fields cleanly to the right of the portrait (zero clipping, zero overlap!)
        void PlaceTopRect(TMP_Text t, float topOffset, float height, float fontSize, TextAlignmentOptions align)
        {
            if (t == null) return;
            t.transform.SetParent(textParent, false);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(146f, -topOffset - height);
            rt.offsetMax = new Vector2(-42f, -topOffset);
            rt.localScale = Vector3.one;
            t.fontSize = fontSize;
            t.enableAutoSizing = false;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        PlaceTopRect(nameText,        14f, 26f, 18f,   TextAlignmentOptions.MidlineLeft);
        PlaceTopRect(typeText,        40f, 20f, 12.5f, TextAlignmentOptions.MidlineLeft);
        PlaceTopRect(playerNameText,  40f, 20f, 11.5f, TextAlignmentOptions.MidlineRight);
        PlaceTopRect(descriptionText, 62f, 40f, 12f,   TextAlignmentOptions.TopLeft);
        PlaceTopRect(healthText,     104f, 20f, 12f,   TextAlignmentOptions.MidlineLeft);

        if (healthBarFill != null)
        {
            Transform barRoot = (healthBarFill.transform.parent != null && healthBarFill.transform.parent != textParent && healthBarFill.transform.parent != panel.transform)
                ? healthBarFill.transform.parent : healthBarFill.transform;
            barRoot.SetParent(textParent, false);
            RectTransform brt = barRoot.GetComponent<RectTransform>();
            if (brt != null)
            {
                brt.anchorMin = new Vector2(0f, 1f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.pivot = new Vector2(0.5f, 1f);
                brt.offsetMin = new Vector2(146f, -138f);
                brt.offsetMax = new Vector2(-42f, -126f);
                brt.localScale = Vector3.one;
            }
            if (barRoot != healthBarFill.transform)
            {
                RectTransform fRt = healthBarFill.rectTransform;
                fRt.anchorMin = Vector2.zero;
                fRt.anchorMax = Vector2.one;
                fRt.offsetMin = Vector2.zero;
                fRt.offsetMax = Vector2.zero;
            }
            healthBarFill.color = new Color(0.28f, 0.78f, 0.34f, 1f);
        }
    }

    private void Update()
    {
        if (trackedUnit != null) RefreshHealth();
    }

    // ─── AoE4 Unit Class Information ─────────────────────────────────────

    public static (string classTitle, string description) GetAoE4UnitDetails(Unit unit)
    {
        if (unit == null) return ("", "");

        if (unit is Builder || (unit.UnitType != null && unit.UnitType.Contains("Builder")) || (unit.UnitName != null && unit.UnitName.Contains("Builder")))
        {
            return (
                "<color=#E5C158><b>MASTER BUILDER & ENGINEER</b></color>",
                "Worker & Builder - Gathers Food, Wood, Gold & constructs fortifications. Dedicated construction specialist with accelerated building speed."
            );
        }
        if (unit is Villager || (unit.UnitType != null && unit.UnitType.Contains("Villager")) || (unit.UnitName != null && unit.UnitName.Contains("Villager")))
        {
            return (
                "<color=#E5C158><b>WORKER & VILLAGER</b></color>",
                "Worker & Builder - Gathers Food, Wood, Gold & constructs fortifications. The economic backbone of the empire."
            );
        }
        if (unit is Infantry || (unit.UnitType != null && unit.UnitType.Contains("Infantry")) || (unit.UnitName != null && unit.UnitName.Contains("Infantry")))
        {
            return (
                "<color=#E5C158><b>HEAVY MELEE INFANTRY</b></color>",
                "Heavy Melee Infantry - Strong vs Spearmen & Buildings. Armed with broadsword and reinforced shield for frontline combat."
            );
        }
        if (unit is Cavalry || (unit.UnitType != null && unit.UnitType.Contains("Cavalry")) || (unit.UnitName != null && unit.UnitName.Contains("Cavalry")))
        {
            return (
                "<color=#E5C158><b>ROYAL LANCER CAVALRY</b></color>",
                "Royal Lancer Cavalry - Fast flanking shock unit. High mobility and devastating charge damage against unfortified enemies."
            );
        }

        string rawType = string.IsNullOrEmpty(unit.UnitType) ? unit.UnitName : unit.UnitType;
        string title = $"<color=#E5C158><b>{SanitizeName(rawType).ToUpper()}</b></color>";
        string desc = !string.IsNullOrEmpty(unit.UnitDescription)
            ? unit.UnitDescription.Replace("—", "-").Replace("–", "-")
            : "Imperial Realm Unit - Trained at specialized kingdom military structures.";
        return (title, desc);
    }

    // ─── Public API ──────────────────────────────────────────────────────

    public void ShowUnit(Unit unit)
    {
        ApplyCleanAoE4Layout();
        ResourceInfoUI.Instance?.Hide();
        BuildingInfoUI.Instance?.Hide();
        ResourceBuildingUI.Instance?.Hide();
        if (unit == null) return;
        trackedUnit = unit;
        if (portraitDisplay != null)
        {
            if (portraitDisplay.transform.parent != null)
                portraitDisplay.transform.parent.gameObject.SetActive(true);
            portraitDisplay.gameObject.SetActive(true);
            string portKey = (unit is Cavalry) ? "HUD/portrait_cavalry"
                           : (unit is Infantry) ? "HUD/portrait_infantry"
                           : "HUD/portrait_villager";
            Texture2D pTex = Resources.Load<Texture2D>(portKey);
            if (pTex != null) { portraitDisplay.texture = pTex; portraitDisplay.color = Color.white; }
        }

        singleGroup?.SetActive(true);
        multiGroup?.SetActive(false);
        ClearTypeLines();

        var (classTitle, aoe4Desc) = GetAoE4UnitDetails(unit);

        if (nameText)        nameText.text        = $"<color=#F5D36C><b>{SanitizeName(unit.UnitName)}</b></color>";
        if (playerNameText)  playerNameText.text  = "";
        if (typeText)        typeText.text        = classTitle;
        if (descriptionText)
        {
            descriptionText.text = (unit is Villager)
                ? "Direct Harvester & Builder - Right-click wood, gold, berries, or deer to gather directly. Build Houses (+10 Pop) & structures on the right!"
                : aoe4Desc;
            descriptionText.color = MinAgePalette.ParchmentText;
        }

        RefreshHealth();
        if (panel != null) panel.SetActive(true);
        if (unit.UnitType == "Builder")
            BuildMenuUI.Instance?.ShowForBuilder();
        else if (unit is Villager)
        {
            BuildMenuUI.Instance?.RestoreAllButtons();
            BuildMenuUI.Instance?.Show();
        }
        else
            BuildMenuUI.Instance?.Hide();

        panel.SetActive(true);
    }

    public void ShowEnemyUnit(Unit unit)
    {
        ResourceInfoUI.Instance?.Hide();
        BuildingInfoUI.Instance?.Hide();
        ResourceBuildingUI.Instance?.Hide();
        if (unit == null) return;
        trackedUnit = unit;
        if (portraitDisplay != null) portraitDisplay.gameObject.SetActive(false);

        singleGroup?.SetActive(true);
        multiGroup?.SetActive(false);
        ClearTypeLines();

        var (classTitle, aoe4Desc) = GetAoE4UnitDetails(unit);

        if (nameText)        nameText.text        = SanitizeName(unit.UnitName);
        if (playerNameText)  playerNameText.text  = $"<color=#FF7777>Hostile Realm (Player {unit.OwnerPlayerId + 1})</color>";
        if (typeText)        typeText.text        = classTitle;
        if (descriptionText) descriptionText.text = aoe4Desc;

        RefreshHealth();
        BuildMenuUI.Instance?.Hide();
        if (panel != null) panel.SetActive(true);
    }

    public void ShowMultiple(List<Unit> units)
    {
        ResourceBuildingUI.Instance?.Hide();
        trackedUnit = null;
        if (portraitDisplay != null) portraitDisplay.gameObject.SetActive(false);
        singleGroup?.SetActive(false);
        multiGroup?.SetActive(true);
        ClearTypeLines();

        int total = 0;
        Dictionary<string, int> counts = new Dictionary<string, int>();
        foreach (Unit u in units)
        {
            if (u == null) continue;
            total++;
            string clean = SanitizeName(u.UnitName);
            if (!counts.ContainsKey(clean)) counts[clean] = 0;
            counts[clean]++;
        }

        if (totalCountText != null)
            totalCountText.text = $"<color=#E5C158><b>{total} Units Selected</b></color>";

        foreach (var kvp in counts)
        {
            if (typeLinePrefab == null || typeListContainer == null) break;
            GameObject line = Instantiate(typeLinePrefab, typeListContainer);
            TMP_Text txt    = line.GetComponent<TMP_Text>();
            if (txt != null) txt.text = $"<color=#E0C068>{kvp.Key}</color>  x  <b>{kvp.Value}</b>";
            typeLines.Add(line);
        }

        // Show type bar icons
        SelectionTypeBar.Instance?.ShowTypes(units);

        // Show build menu if any villagers
        bool hasVillager = false;
        foreach (Unit u in units)
            if (u is Villager) { hasVillager = true; break; }
        if (hasVillager) BuildMenuUI.Instance?.Show();
        else             BuildMenuUI.Instance?.Hide();

        panel.SetActive(true);
    }

    public void Hide()
    {
        trackedUnit = null;
        if (portraitDisplay != null) portraitDisplay.gameObject.SetActive(false);
        BuildMenuUI.Instance?.Hide();
        if (panel != null) panel.SetActive(false);
        ClearTypeLines();
    }

    // ─── Private ─────────────────────────────────────────────────────────

    private void RefreshHealth()
    {
        if (trackedUnit == null) return;
        float ratio = (float)trackedUnit.CurrentHealth / Mathf.Max(1, trackedUnit.MaxHealth);
        if (healthText)    healthText.text         = $"<color=#E5C158>HP</color>  {trackedUnit.CurrentHealth} / {trackedUnit.MaxHealth}";
        if (healthBarFill) healthBarFill.fillAmount = Mathf.Clamp01(ratio);
    }

    public static string SanitizeName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        string clean = raw.Replace("(Clone)", "").Trim();
        if (clean == "Animal") clean = "Deer";
        return clean;
    }

    private void ClearTypeLines()
    {
        foreach (var go in typeLines) if (go) Destroy(go);
        typeLines.Clear();
    }

    /// <summary>
    /// Clears the static Instance when this object dies.
    /// </summary>
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
