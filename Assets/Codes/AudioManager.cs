using System;
using System.Collections.Generic;
using UnityEngine;

public enum SoundType
{
    BuildPlace,
    BuildFail,
    Dismantle,
    PlayerMine
}

[Serializable]
public class SoundData
{
    public SoundType type;
    public AudioClip clip;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Range(0.5f, 1.5f)]
    public float pitchMin = 0.95f;

    [Range(0.5f, 1.5f)]
    public float pitchMax = 1.05f;
}

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("SFX")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private List<SoundData> sounds = new List<SoundData>();

    private Dictionary<SoundType, SoundData> soundMap;
    
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.P))
        {
            Play(SoundType.BuildPlace);
        }
    }
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        soundMap = new Dictionary<SoundType, SoundData>();

        foreach (SoundData sound in sounds)
        {
            if (sound == null)
            {
                continue;
            }

            if (!soundMap.ContainsKey(sound.type))
            {
                soundMap.Add(sound.type, sound);
            }
        }
    }

    public static void Play(SoundType type)
    {
        if (Instance == null)
        {
            return;
        }

        Instance.PlayInternal(type);
    }

    private void PlayInternal(SoundType type)
    {
        if (sfxSource == null)
        {
            Debug.LogWarning("AudioManager: Sfx Source가 연결되어 있지 않아.");
            return;
        }

        if (!soundMap.TryGetValue(type, out SoundData sound))
        {
            Debug.LogWarning("AudioManager: Sounds 리스트에 등록되지 않은 사운드야: " + type);
            return;
        }

        if (sound.clip == null)
        {
            Debug.LogWarning("AudioManager: AudioClip이 비어 있어: " + type);
            return;
        }

        sfxSource.pitch = UnityEngine.Random.Range(sound.pitchMin, sound.pitchMax);
        sfxSource.PlayOneShot(sound.clip, sound.volume);

        Debug.Log("사운드 재생: " + type);
    }
}