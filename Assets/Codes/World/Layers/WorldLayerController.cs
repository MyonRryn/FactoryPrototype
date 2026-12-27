using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// The factory remains in the default 2D physics world. SurfaceScene is
/// additive but owns a distinct PhysicsScene2D, so both worlds share XY
/// coordinates without sharing contacts, camera visibility or placement data.
/// </summary>
[DefaultExecutionOrder(-500)]
public sealed class WorldLayerController : MonoBehaviour
{
    public enum WorldLayer { Underground, Surface }
    public const string MainSceneName = "MainScene";
    public const string UndergroundSceneName = "UndergroundScene";
    public const string SurfaceSceneName = "SurfaceScene";
    public const string SurfaceVisualLayerName = "SurfaceVisual";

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
    private Camera worldCamera;
    private int originalCameraMask;
    private int surfaceVisualLayer = -1;
    private GameObject sharedLight, sharedHighlight;
    private readonly Dictionary<GameObject, int> originalVisualLayers = new();
    private RobotFollower robot;
    private BuildingPlacer placer;
    private PlayerInteractionController interaction;
    private InventoryUI inventory;
    private SurfaceWorldGenerator surface;
    private Vector3 undergroundPosition, surfacePosition;
    private Scene undergroundScene, surfaceScene;
    private SpriteRenderer playerSprite, robotSprite;
    private int playerOriginalOrder, robotOriginalOrder;

    // Keep managers and UI in MainScene, but leave rigidbody actors in their
    // actual owning world scenes. Factory instantiation keeps using UndergroundScene.
    private static readonly HashSet<string> SharedRoots = new()
    {
        "Main Camera", "Global Light 2D", "InteractionHIghlight",
        "GameSystem", "EventSystem", "ItemDatabase"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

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
        surfaceVisualLayer = LayerMask.NameToLayer(SurfaceVisualLayerName);
        if (surfaceVisualLayer < 0)
        {
            Debug.LogError("MOTE: SurfaceVisual 레이어가 없어. ProjectSettings/TagManager.asset을 확인해.");
            yield break;
        }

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

        // The active scene never changes on layer travel. Instantiated belts,
        // items and buildings still live in the default underground physics world.
        SceneManager.SetActiveScene(undergroundScene);
        foreach (GameObject root in undergroundScene.GetRootGameObjects())
            if (SharedRoots.Contains(root.name))
                SceneManager.MoveGameObjectToScene(root, main);

        foreach (GameObject root in main.GetRootGameObjects())
        {
            if (root.name == "Global Light 2D") sharedLight = root;
            else if (root.name == "InteractionHIghlight") sharedHighlight = root;
        }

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

        worldCamera = cameraFollow != null ? cameraFollow.GetComponent<Camera>() : Camera.main;
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null)
        {
            Debug.LogError("MOTE: 월드 카메라가 없어.");
            yield break;
        }
        originalCameraMask = worldCamera.cullingMask;

        // The player must not briefly see underground terrain while loading.
        bool cameraWasEnabled = worldCamera.enabled;
        if (cameraWasEnabled) worldCamera.enabled = false;

        surfaceScene = SceneManager.GetSceneByName(SurfaceSceneName);
        // Opening SurfaceScene directly in the editor gives it the default
        // physics scene. Reload only that empty authored scene with local physics.
        if (surfaceScene.isLoaded &&
            surfaceScene.GetPhysicsScene2D().Equals(Physics2D.defaultPhysicsScene))
        {
            AsyncOperation unload = SceneManager.UnloadSceneAsync(surfaceScene);
            if (unload == null)
            {
                worldCamera.enabled = cameraWasEnabled;
                Debug.LogError("MOTE: 독립 지상 물리 공간 초기화 실패.");
                yield break;
            }
            yield return unload;
            surfaceScene = SceneManager.GetSceneByName(SurfaceSceneName);
        }
        if (!surfaceScene.isLoaded)
        {
            var parameters = new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D);
            AsyncOperation load = SceneManager.LoadSceneAsync(SurfaceSceneName, parameters);
            if (load == null)
            {
                worldCamera.enabled = cameraWasEnabled;
                Debug.LogError("MOTE: SurfaceScene을 로드할 수 없어.");
                yield break;
            }
            yield return load;
            surfaceScene = SceneManager.GetSceneByName(SurfaceSceneName);
        }
        if (!surfaceScene.isLoaded)
        {
            worldCamera.enabled = cameraWasEnabled;
            yield break;
        }

        PhysicsScene2D surfacePhysics = surfaceScene.GetPhysicsScene2D();
        if (!surfacePhysics.IsValid() || surfacePhysics.Equals(Physics2D.defaultPhysicsScene))
        {
            worldCamera.enabled = cameraWasEnabled;
            Debug.LogError("MOTE: 독립 지상 PhysicsScene2D 생성 실패.");
            yield break;
        }

        foreach (GameObject root in surfaceScene.GetRootGameObjects())
        {
            surface = root.GetComponentInChildren<SurfaceWorldGenerator>(true);
            if (surface != null) break;
        }
        if (surface == null || !surface.Generate(seed, Vector3.zero,
                groundRenderer != null ? groundRenderer.sharedMaterial : null))
        {
            worldCamera.enabled = cameraWasEnabled;
            Debug.LogError("MOTE: 지상 지형 생성 실패. SurfaceScene과 SurfaceArt를 확인해.");
            yield break;
        }

        gameObject.AddComponent<SurfacePhysicsStepper>().Initialize(surfacePhysics);
        undergroundPosition = player.transform.position;
        surfacePosition = new Vector3(.5f, .5f, undergroundPosition.z);
        ready = true;
        SwitchTo(WorldLayer.Surface);
        worldCamera.enabled = cameraWasEnabled;
        Debug.Log("MOTE: 지상/지하 좌표 및 물리 공간 분리 완료.");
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
        if (IsSurface && surface != null && player != null)
            surface.UpdateStreaming(player.transform.position);
        // Feet are compared only within the actor's owning world.
        if (playerSprite != null)
            playerSprite.sortingOrder = IsSurfaceScene(player.gameObject.scene)
                ? -Mathf.FloorToInt(playerSprite.bounds.min.y * 16f)
                : playerOriginalOrder;
        if (robotSprite != null)
            robotSprite.sortingOrder = IsSurfaceScene(robot.gameObject.scene)
                ? -Mathf.FloorToInt(robotSprite.bounds.min.y * 16f)
                : robotOriginalOrder;
    }

    public static bool IsSurfaceScene(Scene scene) => scene.IsValid() && scene.name == SurfaceSceneName;

    // Surface renderers alone use the dedicated camera layer. Tree and wall
    // colliders keep their existing Building physics layer.
    public static void MarkSurfaceVisual(GameObject visual)
    {
        if (visual == null) return;
        int layer = LayerMask.NameToLayer(SurfaceVisualLayerName);
        if (layer >= 0) visual.layer = layer;
    }

    private void ApplyVisualLayer(GameObject root, bool useSurfaceLayer, bool includeRoot = false)
    {
        if (root == null) return;
        if (includeRoot) SetVisualObjectLayer(root, useSurfaceLayer);
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            SetVisualObjectLayer(renderer.gameObject, useSurfaceLayer);
    }

    private void SetVisualObjectLayer(GameObject visual, bool useSurfaceLayer)
    {
        if (visual == null) return;
        if (useSurfaceLayer)
        {
            if (!originalVisualLayers.ContainsKey(visual))
                originalVisualLayers.Add(visual, visual.layer);
            visual.layer = surfaceVisualLayer;
        }
        else if (originalVisualLayers.TryGetValue(visual, out int original))
        {
            visual.layer = original;
            originalVisualLayers.Remove(visual);
        }
    }

    private void ApplyCameraVisibility(bool showSurface)
    {
        // Global light and selection highlight are shared, not copies.
        ApplyVisualLayer(sharedLight, showSurface, true);
        ApplyVisualLayer(sharedHighlight, showSurface, true);
        int surfaceMask = 1 << surfaceVisualLayer;
        int uiMask = LayerMask.GetMask("UI");
        worldCamera.cullingMask = showSurface
            ? surfaceMask | (originalCameraMask & uiMask)
            : originalCameraMask & ~surfaceMask;
    }

    // Transfer the actual rigidbody root so it enters the destination scene's
    // physics world. References to inventory, animations and research survive.
    public bool TryTransferActor(GameObject actor, Scene destination)
    {
        if (actor == null || !destination.isLoaded ||
            (destination != undergroundScene && destination != surfaceScene)) return false;
        if (actor.scene != destination)
        {
            if (actor.transform.parent != null)
            {
                Debug.LogWarning("MOTE: 월드 이동 대상은 씬의 루트 오브젝트여야 해.", actor);
                return false;
            }
            SceneManager.MoveGameObjectToScene(actor, destination);
        }
        ApplyVisualLayer(actor, IsSurfaceScene(destination));
        return true;
    }

    public bool TryGetWorldEntryPosition(Scene destination, out Vector3 position)
    {
        position = Vector3.zero;
        return placer != null && placer.TryGetLadderPosition(destination, out position);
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

        if (inventory != null && inventory.IsOpen) inventory.Close();
        placer.CancelCurrentMode();
        interaction?.CancelForLayerChange();
        GameUIState.BlockPlayerInteractionForCurrentFrame();

        if (CurrentLayer == WorldLayer.Underground) undergroundPosition = player.transform.position;
        else surfacePosition = player.transform.position;

        Scene targetScene = destination == WorldLayer.Surface ? surfaceScene : undergroundScene;
        if (!TryTransferActor(player.gameObject, targetScene)) return false;
        CurrentLayer = destination;
        Vector3 target = IsSurface ? surfacePosition : undergroundPosition;
        if (IsSurface && surface != null) surface.PrepareAround(target);
        player.TeleportTo(target);
        // Docked or recharging robots are not moved with the player.
        if (robot != null) robot.SnapToPlayerIfFollowing();
        ApplyCameraVisibility(IsSurface);
        Physics2D.SyncTransforms();
        if (cameraFollow != null) cameraFollow.SnapToTarget();
        return true;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        if (worldCamera != null) worldCamera.cullingMask = originalCameraMask;
        foreach (var pair in originalVisualLayers)
            if (pair.Key != null) pair.Key.layer = pair.Value;
        originalVisualLayers.Clear();
        Instance = null;
    }
}

