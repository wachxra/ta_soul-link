using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class UIManager : MonoBehaviour
{
    [Header("Heart Settings")]
    public Image[] hearts;
    public Sprite fullHeart;
    public Sprite emptyHeart;

    [Header("Scene Settings")]
    public string gameOverSceneName = "GameOver";

    [Header("Skill UI")]
    public Image skillEIcon;
    public Image skillFIcon;

    [Header("Skill F Sprites")]
    public Sprite fHumanSprite;
    public Sprite fSpiritSprite;

    [Header("Skill E Sprites - Human")]
    public Sprite eHumanIdle;
    public Sprite eHumanLever;
    public Sprite eHumanDoor;

    [Header("Skill E Sprites - Spirit")]
    public Sprite eSpiritIdle;
    public Sprite eSpiritLever;
    public Sprite eSpiritPossessBox;

    [Header("UI Parent")]
    public GameObject uiParent;

    public bool GameHUDVisible => IsGameplayScene();

    private PlayerHealth playerHealth;
    private bool isSpirit = false;
    private string currentContext = "Idle";

    private void Start()
    {
        BindPlayer();
        SetUIActive(IsGameplayScene());
    }

    private bool IsGameplayScene()
    {
        string scene = SceneManager.GetActiveScene().name;
        return GameplaySceneRoute.IsGameplay(scene);
    }

    private void BindPlayer()
    {
        playerHealth = GameObject.FindGameObjectWithTag("Player")?.GetComponent<PlayerHealth>();
        if (playerHealth != null) UpdateHearts();
        UpdateSkillIcons();
    }

    private void Update()
    {
        if (playerHealth == null || !IsGameplayScene()) return;
        UpdateHearts();

        if (playerHealth.currentLife <= 0)
        {
            playerHealth.ResetLife();
            SceneManager.LoadScene(gameOverSceneName);
        }
    }

    public void SetUIActive(bool active)
    {
        // Game HUD is always visible in the two gameplay levels.
        // Pause/cutscene requests cannot hide it while in gameplay.
        bool visible = IsGameplayScene();
        if (uiParent != null)
        {
            if (visible || !transform.IsChildOf(uiParent.transform))
                uiParent.SetActive(visible);
            CanvasGroup group = uiParent.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = visible ? 1f : 0f;
        }
        if (hearts != null)
            foreach (var heart in hearts) SetImageVisible(heart, visible);
        SetImageVisible(skillEIcon, visible);
        SetImageVisible(skillFIcon, visible);
    }

    private static void SetImageVisible(Image image, bool visible)
    {
        if (image == null) return;
        if (visible) image.gameObject.SetActive(true);
        image.enabled = visible;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        isSpirit = false;
        currentContext = "Idle";
        BindPlayer();
        string currentScene = scene.name;

        if (GameplaySceneRoute.IsGameplay(currentScene))
        {
            SetUIActive(true);
        }
        else
        {
            SetUIActive(false);
        }
    }

    #region Heart UI
    private void UpdateHearts()
    {
        if (hearts == null || playerHealth == null) return;
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] == null) continue;
            if (i < playerHealth.currentLife)
                hearts[i].sprite = fullHeart;
            else
                hearts[i].sprite = emptyHeart;
        }
    }
    #endregion

    #region Skill UI
    public void SetForm(bool spirit)
    {
        isSpirit = spirit;
        UpdateSkillIcons();
    }

    public void SetContext(string context)
    {
        currentContext = context;
        UpdateSkillIcons();
    }

    private void UpdateSkillIcons()
    {
        if (skillFIcon != null)
            skillFIcon.sprite = isSpirit ? fSpiritSprite : fHumanSprite;

        if (skillEIcon != null)
        {
            if (!isSpirit)
            {
                switch (currentContext)
                {
                    case "Lever": skillEIcon.sprite = eHumanLever; break;
                    case "Door": skillEIcon.sprite = eHumanDoor; break;
                    default: skillEIcon.sprite = eHumanIdle; break;
                }
            }
            else
            {
                switch (currentContext)
                {
                    case "Lever": skillEIcon.sprite = eSpiritLever; break;
                    case "Box": skillEIcon.sprite = eSpiritPossessBox; break;
                    default: skillEIcon.sprite = eSpiritIdle; break;
                }
            }
        }
    }
    #endregion
}