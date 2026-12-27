using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Both world scenes stay loaded. Common roots are moved out of the legacy
/// underground scene at runtime so its existing serialized references survive.
/// The underground Grid remains the only construction/logistics Grid.
/// </summary>
[DefaultExecutionOrder(-500)]
public sealed class WorldLayerController : MonoBehaviour
{
    public enum WorldLayer { Underground, Surface }
    public const string MainSceneName = "MainScene";
    public const string UndergroundSceneName = "UndergroundScene";
    public const string SurfaceSceneName = "SurfaceScene";

    // Separate physics/rendering coordinates without changing underground grid
    // keys or the collision layers used by the existing factory.
    public static readonly Vector3 SurfaceOrigin = new Vector3(4096f, 0f, 0f);
    public static WorldLayerController Instance { get; private set; }
    public static bool IsSurface => Instance != null && Instance.CurrentLayer == WorldLayer.Surface;
    public static bool IsReady => Instance != null && Instance.ready;
    public WorldLayer CurrentLayer { get; private set; } = WorldLayer.Underground;
    [SerializeField] private KeyCode temporarySwitchKey = KeyCode.F6;
    public KeyCode TemporarySwitchKey => temporarySwitchKey;
    public SurfaceWorldGenerator SurfaceWorld => surface;
    public bool IsInventoryOpen => inventory != null && inventory.IsOpen;

    private bool ready;
    private PlayerMovement player;
    private CameraFollow cameraFollow;
    private RobotFollower robot;
    private BuildingPlacer placer;
    private PlayerInteractionController interaction;
    private InventoryUI inventory;
    private SurfaceWorldGenerator surface;
    private Vector3 undergroundPosition, surfacePosition;
    private Scene undergroundScene;
    private SpriteRenderer playerSprite, robotSprite;
    private int playerOriginalOrder, robotOriginalOrder;

    // These are the actual legacy scene roots. Move the entire GameSystem
    // hierarchy to retain its UI, controllers and PowerNetworkManager links.
    private static readonly HashSet<string> SharedRoots = new HashSet<string>
    {
        "Main Camera", "Global Light 2D", "Player", "InteractionHIghlight",
        "Robot", "GameSystem", "EventSystem", "ItemDatabase"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    // Existing editor workflow: pressing Play in UndergroundScene still works.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapLegacyScene()
    {
        if (SceneManager.GetSceneByName(MainSceneName).isLoaded || Instance != null) return;
        if (SceneManager.GetSceneByName(UndergroundSceneName).isLoaded ||
            SceneManager.GetSceneByName(SurfaceSceneName).isLoaded)
            SceneManager.LoadSceneAsync(MainSceneName, LoadSceneMode.Additive);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private IEnumerator Start()
    {
        Scene main = gameObject.scene;
        undergroundScene = SceneManager.GetSceneByName(UndergroundSceneName);
        if (!undergroundScene.isLoaded)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(UndergroundSceneName, LoadSceneMode.Additive);
            if (load == null) { Debug.LogError("MOTE: UndergroundScene을 로드할 수 없어."); yield break; }
            yield return load;
            undergroundScene = SceneManager.GetSceneByName(UndergroundSceneName);
        }
        if (!undergroundScene.isLoaded) yield break;

        // Newly instantiated factory goods still belong to the underground
        // scene even while the PLAYER is on the surface.
        SceneManager.SetActiveScene(undergroundScene);
        foreach (GameObject root in undergroundScene.GetRootGameObjects())
            if (SharedRoots.Contains(root.name))
                SceneManager.MoveGameObjectToScene(root, main);

        player = FindFirstObjectByType<PlayerMovement>();
        cameraFollow = FindFirstObjectByType<CameraFollow>();
        robot = FindFirstObjectByType<RobotFollower>();
        placer = FindFirstObjectByType<BuildingPlacer>();
        if (player == null || placer == null)
        {
            Debug.LogError("MOTE: 플레이어 또는 지하 BuildingPlacer가 없어.");
            yield break;
        }
        playerSprite = player.GetComponentInChildren<SpriteRenderer>();
        robotSprite = robot != null ? robot.GetComponentInChildren<SpriteRenderer>() : null;
        playerOriginalOrder = playerSprite != null ? playerSprite.sortingOrder : 0;
        robotOriginalOrder = robotSprite != null ? robotSprite.sortingOrder : 0;
        interaction = player.GetComponent<PlayerInteractionController>();
        inventory = FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
        var ore = FindFirstObjectByType<SeededOreGenerator>();
        int seed = ore != null ? ore.Seed : 12345;
        var ground = FindFirstObjectByType<BackgroundTilemapGenerator>();
        var groundRenderer = ground != null ? ground.GetComponent<TilemapRenderer>() : null;

        // Avoid showing a temporary underground view while the surface loads.
        Camera startupCamera = Camera.main;
        bool cameraWasEnabled = startupCamera != null && startupCamera.enabled;
        if (cameraWasEnabled) startupCamera.enabled = false;
        Scene destination = SceneManager.GetSceneByName(SurfaceSceneName);
        if (!destination.isLoaded)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SurfaceSceneName, LoadSceneMode.Additive);
            if (load == null)
            {
                if (cameraWasEnabled) startupCamera.enabled = true;
                Debug.LogError("MOTE: SurfaceScene을 로드할 수 없어.");
                yield break;
            }
            yield return load;
            destination = SceneManager.GetSceneByName(SurfaceSceneName);
        }
        if (!destination.isLoaded)
        {
            if (cameraWasEnabled) startupCamera.enabled = true;
            yield break;
        }
        foreach (GameObject root in destination.GetRootGameObjects())
        {
            surface = root.GetComponentInChildren<SurfaceWorldGenerator>(true);
            if (surface != null) break;
        }
        if (surface == null || !surface.Generate(seed, SurfaceOrigin,
                groundRenderer != null ? groundRenderer.sharedMaterial : null))
        {
            if (cameraWasEnabled) startupCamera.enabled = true;
            Debug.LogError("MOTE: 지상 지형 생성 실패. SurfaceScene과 SurfaceArt를 확인해.");
            yield break;
        }

        undergroundPosition = player.transform.position;
        surfacePosition = SurfaceOrigin + new Vector3(.5f, .5f, undergroundPosition.z);
        ready = true;
        SwitchTo(WorldLayer.Surface);
        if (cameraWasEnabled) startupCamera.enabled = true;
        Debug.Log("MOTE: 지상/지하 로딩 완료. 지상에서 시작해.");
    }

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!ready || !Input.GetKeyDown(temporarySwitchKey)) return;
        SwitchTo(IsSurface ? WorldLayer.Underground : WorldLayer.Surface);
#endif
    }

    private void LateUpdate()
    {
        if (!ready) return;
        // Compare the feet with tree trunks on the same sorting layer.
        if (playerSprite != null)
            playerSprite.sortingOrder = IsSurface
                ? -Mathf.FloorToInt((playerSprite.bounds.min.y - SurfaceOrigin.y) * 16f)
                : playerOriginalOrder;
        if (robotSprite != null)
            robotSprite.sortingOrder = IsSurfacePosition(robotSprite.transform.position)
                ? -Mathf.FloorToInt((robotSprite.bounds.min.y - SurfaceOrigin.y) * 16f)
                : robotOriginalOrder;
    }

    public bool SwitchViaLadder(Vector3 destinationPosition)
    {
        if (!ready || player == null || placer == null || !placer.HasPlacedLadder ||
            GameUIState.IsModalOpen) return false;
        if (IsSurface) undergroundPosition = destinationPosition;
        else surfacePosition = destinationPosition;
        return SwitchTo(IsSurface ? WorldLayer.Underground : WorldLayer.Surface);
    }

    public bool SwitchTo(WorldLayer destination)
    {
        if (!ready || player == null || destination == CurrentLayer || GameUIState.IsModalOpen)
            return false;

        // Leave no modal, ghost, drag, mining or power-selection state behind.
        if (inventory != null && inventory.IsOpen) inventory.Close();
        placer.CancelCurrentMode();
        interaction?.CancelForLayerChange();
        GameUIState.BlockPlayerInteractionForCurrentFrame();

        if (CurrentLayer == WorldLayer.Underground) undergroundPosition = player.transform.position;
        else surfacePosition = player.transform.position;

        CurrentLayer = destination;
        Vector3 target = IsSurface ? surfacePosition : undergroundPosition;
        player.TeleportTo(target);
        if (robot != null) robot.SnapToPlayerIfFollowing();
        Physics2D.SyncTransforms();
        if (cameraFollow != null) cameraFollow.SnapToTarget();
        return true;
    }

    // Useful for future layer-aware exploration and companion behavior.
    public static bool IsSurfacePosition(Vector3 position)
        => position.x >= SurfaceOrigin.x - 128f && position.x <= SurfaceOrigin.x + 128f;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}


