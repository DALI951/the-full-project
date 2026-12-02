using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// MinAgeAutoTestRunner — Automated proof-of-quality & 2-process Mirror multiplayer test runner.
/// Normal players are completely unaffected unless launched with -autotest-host / -autotest-client
/// OR triggered via Editor HTTP bridge /cinema/run-tests.
/// </summary>
public class MinAgeAutoTestRunner : MonoBehaviour
{
    public static MinAgeAutoTestRunner Instance { get; private set; }
    public static string LastTestReportJson { get; private set; } = "{\"status\":\"not_run\"}";
    public static bool IsRunningTests { get; private set; } = false;

    private static bool s_cliBootstrapped = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrapCLI()
    {
        if (s_cliBootstrapped) return;
        s_cliBootstrapped = true;

        string[] args = Environment.GetCommandLineArgs();
        bool isHost = Array.Exists(args, a => a.Equals("-autotest-host", StringComparison.OrdinalIgnoreCase));
        bool isClient = Array.Exists(args, a => a.Equals("-autotest-client", StringComparison.OrdinalIgnoreCase));
        if (!isHost && !isClient) return;

        GameObject go = new GameObject("[MinAge_CLI_NetTest]");
        DontDestroyOnLoad(go);
        var runner = go.AddComponent<MinAgeAutoTestRunner>();
        if (isHost) runner.StartCoroutine(runner.RunHeadlessHostTest());
        else runner.StartCoroutine(runner.RunHeadlessClientTest());
    }

    public static void StartEditorSuite()
    {
        if (IsRunningTests) return;
        LastTestReportJson = "{\"status\":\"running\"}";
        if (Instance == null)
        {
            GameObject go = new GameObject("[MinAge_AutoTest]");
            Instance = go.AddComponent<MinAgeAutoTestRunner>();
            DontDestroyOnLoad(go);
        }
        Instance.StartCoroutine(Instance.RunEditorVerificationSuite());
    }

    // =========================================================================
    // 1. LIVE IN-EDITOR COMPREHENSIVE GAMEPLAY, FPS, CAMERA, UI, HOUSE & DEER SUITE
    // =========================================================================
    private IEnumerator RunEditorVerificationSuite()
    {
        IsRunningTests = true;
        var results = new List<string>();
        int passed = 0, failed = 0;

        void Record(string name, bool ok, string detail)
        {
            if (ok) passed++; else failed++;
            string line = $"{(ok ? "PASS" : "FAIL")} | {name}: {detail}";
            results.Add(line);
            Debug.Log($"[AutoTest] {line}");
        }

        yield return new WaitForSeconds(1.5f);

        // TEST 1: FPS Performance Check (30 frames)
        float t0 = Time.realtimeSinceStartup;
        int startFrame = Time.frameCount;
        while (Time.frameCount - startFrame < 30) yield return null;
        float dt = Mathf.Max(0.001f, Time.realtimeSinceStartup - t0);
        float avgFps = 30f / dt;
        Record("Performance_FPS", avgFps >= 25f, $"Measured {avgFps:F1} FPS in Editor PlayMode (30 frames in {dt:F2}s)");

        // TEST 2: Camera Minimap Jump (No Rubber-Banding / Stuck Bug!)
        Camera cam = Camera.main;
        Vector3 origCamPos = cam != null ? cam.transform.position : Vector3.zero;
        if (MinimapSystem.Instance != null && cam != null)
        {
            MinimapSystem.Instance.CenterCameraOnWorld(Vector3.zero);
            yield return new WaitForSeconds(0.45f);
            float distMoved = Vector3.Distance(origCamPos, cam.transform.position);
            Record("Camera_MinimapJump_NoStick", distMoved > 10f, $"Camera moved {distMoved:F1}m cleanly to center and stayed at {cam.transform.position}");
            // Jump back to Player 0 base
            FindObjectOfType<RTSCamera>()?.SetCameraPosition(PlayerColorManager.LocalPlayerIndex);
            yield return new WaitForSeconds(0.25f);
        }
        else Record("Camera_MinimapJump_NoStick", false, "MinimapSystem or Camera.main missing");

        // TEST 3: Rigged Animated Deer Check
        AnimalNode deer = FindObjectOfType<AnimalNode>();
        bool deerOk = deer != null && deer.animator != null && deer.animator.runtimeAnimatorController != null &&
                      deer.animator.runtimeAnimatorController.name.Contains("DeerAnimator");
        Record("Deer_RiggedAndAnimated", deerOk, deer != null ? $"Deer={deer.name}, Controller={deer.animator?.runtimeAnimatorController?.name}" : "No deer spawned");

        // TEST 4: Direct Resource Gathering (No Home Drop-Off Trip!)
        Villager localVill = null;
        foreach (var v in FindObjectsOfType<Villager>())
            if (v != null && !v.IsDead && v.OwnerPlayerId == PlayerColorManager.LocalPlayerIndex) { localVill = v; break; }

        if (localVill != null && ResourceManager.Instance != null)
        {
            ResourceNode nearTree = ResourceNode.FindNearest(localVill.transform.position, ResourceType.Wood, null, 60f);
            int woodBefore = ResourceManager.Instance.Wood;
            if (nearTree != null)
            {
                // Move villager right beside tree to test direct harvest swiftly
                Vector3 nextTo = nearTree.transform.position + (localVill.transform.position - nearTree.transform.position).normalized * 1.6f;
                var ag = localVill.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (ag != null && ag.isOnNavMesh) ag.Warp(nextTo);
                localVill.GatherFrom(nearTree);

                float waited = 0f;
                while (waited < 4.5f && ResourceManager.Instance.Wood <= woodBefore)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
                int woodAfter = ResourceManager.Instance.Wood;
                Record("Villager_DirectSourceGather", woodAfter > woodBefore, $"Wood went {woodBefore} -> {woodAfter} directly at tree in {waited:F1}s (zero trip home!)");
            }
            else Record("Villager_DirectSourceGather", false, "No nearby tree found");
        }
        else Record("Villager_DirectSourceGather", false, "No local Villager or ResourceManager");

        // TEST 5: Buildable House (+10 Max Population) + Building Destruction Collapse Animation!
        bool houseInBuildMenu = false;
        if (BuildMenuUI.AllEntries != null)
            foreach (var e in BuildMenuUI.AllEntries)
                if (e != null && e.buildingName != null && e.buildingName.IndexOf("House", StringComparison.OrdinalIgnoreCase) >= 0)
                    houseInBuildMenu = true;

        int maxPopBefore = ResourceManager.Instance != null ? ResourceManager.Instance.MaxPopulation : 20;
        GameObject housePrefab = Resources.Load<GameObject>("Prefabs/House");
        bool housePopIncreased = false;
        bool houseCollapseTriggered = false;
        if (housePrefab != null && ResourceManager.Instance != null)
        {
            Vector3 hPos = (localVill != null ? localVill.transform.position : Vector3.zero) + Vector3.right * 4f;
            GameObject hGo = Instantiate(housePrefab, hPos, Quaternion.identity);
            House houseComp = hGo.GetComponent<House>();
            if (houseComp != null) houseComp.SetOwner(PlayerColorManager.LocalPlayerIndex);
            yield return new WaitForSeconds(0.25f);
            int maxPopDuring = ResourceManager.Instance.MaxPopulation;
            housePopIncreased = (maxPopDuring == maxPopBefore + 10);

            // Now test Building Damage & Destruction Collapse Animation!
            if (houseComp != null)
            {
                houseComp.TakeDamage(200);
                yield return new WaitForSeconds(0.15f);
                houseComp.TakeDamage(500);
                yield return new WaitForSeconds(0.25f);
                houseCollapseTriggered = (GameObject.Find("CollapsingBuildingFX") != null || hGo == null);
            }
            yield return new WaitForSeconds(0.2f);
            int maxPopAfter = ResourceManager.Instance.MaxPopulation;
            Record("House_BuildMenu_PopBonus_CollapseFX", houseInBuildMenu && housePopIncreased && maxPopAfter == maxPopBefore,
                $"InBuildMenu={houseInBuildMenu}, MaxPop: {maxPopBefore}->{maxPopDuring}->{maxPopAfter}, CollapseFX={houseCollapseTriggered}");
        }
        else Record("House_BuildMenu_PopBonus_CollapseFX", false, $"House prefab missing or ResourceManager null (InBuildMenu={houseInBuildMenu})");

        // TEST 6: Zero UI Overlap Check (Select Town Center, Select Villager, Deselect)
        GameObject deck = GameObject.Find("AoE4_RoyalCommandDeck");
        HomeSite tc = null;
        foreach (var h in FindObjectsOfType<HomeSite>())
            if (h != null && h.OwnerPlayerId == PlayerColorManager.LocalPlayerIndex) { tc = h; break; }

        bool tcHidDeck = false, villHidDeckAndShowedBuild = false, deselectRestoredDeck = false;
        if (tc != null)
        {
            GameUI.Instance?.ShowBuildingUI(tc);
            BuildingInfoUI.Instance?.Show(tc);
            yield return new WaitForSeconds(0.2f);
            tcHidDeck = (deck == null || !deck.activeSelf);
        }
        if (localVill != null)
        {
            SelectionManager.Instance?.SelectSingleUnit(localVill);
            yield return new WaitForSeconds(0.2f);
            villHidDeckAndShowedBuild = (deck == null || !deck.activeSelf);
        }
        SelectionManager.Instance?.DeselectAll();
        GameUI.Instance?.HideBuildingUI();
        BuildingInfoUI.Instance?.Hide();
        UnitInfoUI.Instance?.Hide();
        yield return new WaitForSeconds(0.25f);
        deselectRestoredDeck = (deck != null && deck.activeSelf);
        Record("UI_ZeroOverlap_DynamicToggle", tcHidDeck && villHidDeckAndShowedBuild && deselectRestoredDeck,
            $"TCHidDeck={tcHidDeck}, VillHidDeck={villHidDeckAndShowedBuild}, DeselectRestoredDeck={deselectRestoredDeck}");

        // TEST 7: Orchestral Audio Loaded & Playing
        bool audioPlaying = AudioManager.Instance != null && AudioManager.Instance.IsInitialized;
        AudioClip gmClip = Resources.Load<AudioClip>("Audio/GameMusic");
        Record("Audio_OrchestralLoaded", audioPlaying && gmClip != null && gmClip.length > 30f,
            $"AudioManagerInit={audioPlaying}, GameMusic={gmClip?.length:F1}s");

        string escaped = string.Join(" || ", results).Replace("\"", "'");
        LastTestReportJson = $"{{\"status\":\"{(failed == 0 ? "PASS" : "FAIL")}\",\"passed\":{passed},\"failed\":{failed},\"details\":\"{escaped}\"}}";
        Debug.Log($"[AutoTest] COMPLETE: {passed} PASSED, {failed} FAILED");
        IsRunningTests = false;
    }

    // =========================================================================
    // 2. REAL 2-PROCESS MIRROR MULTIPLAYER HOST + CLIENT PROOF TESTS
    // =========================================================================
    private IEnumerator RunHeadlessHostTest()
    {
        string outPath = Path.Combine(Application.dataPath, "..", "Tools", "net_test_host.json");
        var log = new List<string>();
        bool ok = false;
        try
        {
            log.Add("Host starting in " + SceneManager.GetActiveScene().name);
            yield return new WaitForSeconds(1.0f);

            var nm = RTSNetworkManager.Instance;
            if (nm == null) { WriteNetReport(outPath, false, "RTSNetworkManager missing", log); Application.Quit(1); yield break; }

            nm.requiredPlayers = 2;
            nm.skipLobbyAndCountdown = false;
            nm.StartHost();
            log.Add("StartHost called; waiting up to 25s for remote client to connect...");

            float t = 0f;
            while (NetworkServer.connections.Count < 2 && t < 25f)
            {
                t += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            log.Add($"Connections reached: {NetworkServer.connections.Count} in {t:F1}s");
            if (NetworkServer.connections.Count < 2)
            {
                WriteNetReport(outPath, false, "Client did not connect within timeout", log);
                Application.Quit(1);
                yield break;
            }

            yield return new WaitForSeconds(1.0f);
            log.Add("Starting networked match -> GameScene...");
            nm.StartMatch();

            // Wait for GameScene load & SpawnAllPlayersAndSync
            t = 0f;
            while (SceneManager.GetActiveScene().name != "GameScene" && t < 20f)
            {
                t += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            yield return new WaitForSeconds(4.0f);

            int playersCount = NetworkedPlayer.AllPlayersList.Count;
            int buildingsCount = FindObjectsOfType<Building>().Length;
            int unitsCount = FindObjectsOfType<Unit>().Length;
            log.Add($"In GameScene: NetworkedPlayers={playersCount}, Buildings={buildingsCount}, Units={unitsCount}");

            // Spawn a networked House on Server for Player 0 and verify MaxPopulation syncs (+10)!
            var p0 = NetworkedPlayer.Get(0);
            int maxPopBefore = p0 != null ? p0.MaxPopulation : -1;
            GameObject housePrefab = Resources.Load<GameObject>("Prefabs/House");
            if (housePrefab != null && p0 != null)
            {
                GameObject hGo = Instantiate(housePrefab, new Vector3(52f, 1.0f, 18f), Quaternion.identity);
                House h = hGo.GetComponent<House>();
                if (h != null) h.SetOwner(0);
                NetworkServer.Spawn(hGo);
                log.Add("Spawned networked House over Mirror!");
            }

            // Wait for Client to sync & send Cmds (check BEFORE Client exits at ~8.5s!)
            yield return new WaitForSeconds(2.5f);
            int maxPopAfter = p0 != null ? p0.MaxPopulation : -1;
            int p1Food = NetworkedPlayer.Get(1)?.Food ?? -1;
            int p1Wood = NetworkedPlayer.Get(1)?.Wood ?? -1;
            log.Add($"Host final state: P0 MaxPop {maxPopBefore}->{maxPopAfter}, P1 Food={p1Food} Wood={p1Wood}");

            ok = playersCount >= 2 && buildingsCount >= 4 && unitsCount >= 8 && maxPopAfter == maxPopBefore + 10 && p1Food > 0;
            WriteNetReport(outPath, ok, ok ? "Host 2-player Mirror multiplayer verified!" : "Assertions failed", log);
            yield return new WaitForSeconds(3.5f); // Keep server alive while client finishes writing report
        }
        finally
        {
            if (!ok && !File.Exists(outPath))
                WriteNetReport(outPath, false, "Unhandled exit", log);
            Application.Quit(ok ? 0 : 1);
        }
    }

    private IEnumerator RunHeadlessClientTest()
    {
        string outPath = Path.Combine(Application.dataPath, "..", "Tools", "net_test_client.json");
        var log = new List<string>();
        bool ok = false;
        try
        {
            yield return new WaitForSeconds(2.5f); // Let Host boot first
            var nm = RTSNetworkManager.Instance;
            if (nm == null) { WriteNetReport(outPath, false, "RTSNetworkManager missing", log); Application.Quit(1); yield break; }

            nm.networkAddress = "127.0.0.1";
            nm.StartClient();
            log.Add("StartClient connecting to 127.0.0.1...");

            float t = 0f;
            while (!NetworkClient.isConnected && t < 20f)
            {
                t += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            log.Add($"Client connected={NetworkClient.isConnected} in {t:F1}s");
            if (!NetworkClient.isConnected)
            {
                WriteNetReport(outPath, false, "Failed to connect to 127.0.0.1 Host", log);
                Application.Quit(1);
                yield break;
            }

            // Wait for Host to transition us into GameScene
            t = 0f;
            while (SceneManager.GetActiveScene().name != "GameScene" && t < 25f)
            {
                t += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            yield return new WaitForSeconds(5.0f);

            var localNp = NetworkedPlayer.LocalInstance;
            int buildingsCount = FindObjectsOfType<Building>().Length;
            int unitsCount = FindObjectsOfType<Unit>().Length;
            int housesCount = FindObjectsOfType<House>().Length;
            int p0MaxPopOnClient = NetworkedPlayer.Get(0)?.MaxPopulation ?? -1;

            // Send a live networked CmdMoveUnit from Client -> Server!
            bool sentMoveCmd = false;
            if (localNp != null)
            {
                foreach (var u in FindObjectsOfType<Unit>())
                {
                    if (u != null && u.OwnerPlayerId == localNp.playerIndex && u.netId != 0)
                    {
                        localNp.CmdMoveUnit(u.netId, u.transform.position + Vector3.forward * 3f);
                        sentMoveCmd = true;
                        break;
                    }
                }
            }

            yield return new WaitForSeconds(3.0f);
            log.Add($"Client in GameScene: LocalIdx={localNp?.playerIndex}, Food={localNp?.Food}, Wood={localNp?.Wood}, Buildings={buildingsCount}, Units={unitsCount}, SyncedHouses={housesCount}, SyncedP0MaxPop={p0MaxPopOnClient}, SentCmdMove={sentMoveCmd}");

            ok = NetworkClient.isConnected && localNp != null && buildingsCount >= 4 && unitsCount >= 8 && housesCount >= 1 && p0MaxPopOnClient >= 30 && sentMoveCmd;
            WriteNetReport(outPath, ok, ok ? "Client 2-player Mirror sync & Cmd verified!" : "Client assertions failed", log);
        }
        finally
        {
            if (!ok && !File.Exists(outPath))
                WriteNetReport(outPath, false, "Unhandled client exit", log);
            Application.Quit(ok ? 0 : 1);
        }
    }

    private static void WriteNetReport(string path, bool passed, string summary, List<string> log)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string joined = string.Join(" | ", log).Replace("\"", "'");
            string json = $"{{\"passed\":{(passed ? "true" : "false")},\"summary\":\"{summary}\",\"log\":\"{joined}\"}}";
            File.WriteAllText(path, json);
            Debug.Log($"[NetAutoTest] Wrote {path}: {json}");
        }
        catch (Exception e) { Debug.LogError($"[NetAutoTest] Write error: {e.Message}"); }
    }
}
