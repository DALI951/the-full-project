using UnityEngine;
using Mirror;

/// <summary>
/// House — Classic Age of Empires medieval cottage that increases Max Population by +10
/// cleanly across singleplayer (ResourceManager), Mirror multiplayer (NetworkedPlayer), and EnemyAI.
/// </summary>
public class House : Building
{
    [Header("Population Bonus")]
    [SerializeField] private int populationBonus = 10;
    private bool bonusGranted = false;

    protected override void Awake()
    {
        if (string.IsNullOrEmpty(buildingName) || buildingName == "Building")
            buildingName = "House";
        buildingDescription = $"Increases Maximum Population by +{populationBonus}.";
        maxBuildingHealth = 350;
        base.Awake();
    }

    protected override void Start()
    {
        base.Start();
        GrantPopulationBonus();
    }

    private void GrantPopulationBonus()
    {
        if (bonusGranted) return;
        bonusGranted = true;

        if (NetworkServer.active)
        {
            NetworkedPlayer owner = NetworkedPlayer.Get(OwnerPlayerId);
            if (owner != null)
                owner.AddMaxPopulation(populationBonus);
            else if (OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
                ResourceManager.Instance?.AddMaxPopulation(populationBonus);
        }
        else if (!NetworkClient.active)
        {
            if (OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
                ResourceManager.Instance?.AddMaxPopulation(populationBonus);
        }

        if (OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
        {
            ResourceBuildingUI.Instance?.ShowNotification($"<color=#E5C158>House Built!</color> Max Population +{populationBonus}");
            AudioManager.Instance?.PlayBuildingComplete();
        }
    }

    private void OnDestroy()
    {
        if (!bonusGranted) return;
        bonusGranted = false;

        if (NetworkServer.active)
        {
            NetworkedPlayer owner = NetworkedPlayer.Get(OwnerPlayerId);
            if (owner != null)
                owner.AddMaxPopulation(-populationBonus);
        }
        else if (!NetworkClient.active && OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
        {
            ResourceManager.Instance?.AddMaxPopulation(-populationBonus);
        }
    }
}
