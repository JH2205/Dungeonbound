using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

namespace FPSGame
{
    // 점수, 체력 UI, 게임오버와 재시작 관리
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("UI Reference")]
        public Slider healthSlider;
        public TMP_Text scoreText;
        public Image damageFlashImage;
        public GameObject gameOverPanel;
        public TMP_Text finalScoreText;
        public Button restartButton;
        public CanvasGroup hitmarkerCanvasGroup;

        [Header("Damage Flash Settings")]
        public float flashSpeed = 2f;
        public Color flashColor = new Color(1f, 0f, 0f, 0.6f);

        [Header("Audio Setup")]
        public AudioClip backgroundMusic;
        public AudioClip gameOverSound;
        [Range(0f, 1f)]
        public float backgroundMusicVolume = 0.2f;
        [Range(0f, 1f)]
        public float gameOverSoundVolume = 0.3f;

        private int score = 0;
        private bool isGameOver = false;
        private AudioSource audioSource;

        // 다른 스크립트에서 Instance로 접근하고, 중복 생성은 막음
        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        // BGM 재생 + UI 초기화
        void Start()
        {
            Time.timeScale = 1f;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
            if (audioSource != null)
            {
                audioSource.loop = true;
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                audioSource.volume = backgroundMusicVolume;
                if (backgroundMusic != null && RogueliteGame.Instance == null)
                {
                    audioSource.clip = backgroundMusic;
                    audioSource.Play();
                }
            }
            
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(RestartGame);
            }

            UpdateScoreUI();
            
            if (damageFlashImage != null)
            {
                damageFlashImage.color = Color.clear;
            }
        }

        // 피격 플래시 + 히트마커 페이드 아웃
        void Update()
        {
            if (damageFlashImage != null && damageFlashImage.color.a > 0)
            {
                Color curColor = damageFlashImage.color;
                curColor.a = Mathf.MoveTowards(curColor.a, 0f, flashSpeed * Time.deltaTime);
                damageFlashImage.color = curColor;
            }

            if (hitmarkerCanvasGroup != null && hitmarkerCanvasGroup.alpha > 0)
            {
                hitmarkerCanvasGroup.alpha = Mathf.MoveTowards(hitmarkerCanvasGroup.alpha, 0f, 7f * Time.deltaTime);
            }

            if (isGameOver && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartGame();
            }
        }

        public void TriggerDamageFlash()
        {
            if (damageFlashImage != null)
            {
                damageFlashImage.color = flashColor;
            }
        }

        public void TriggerHitmarker(bool weakPoint = false)
        {
            DungeonAudio.Current?.Play(weakPoint ? DungeonSound.WeakHit : DungeonSound.Hit, weakPoint ? .55f : .28f);
            if (hitmarkerCanvasGroup != null)
            {
                if (hitmarkerCanvasGroup.TryGetComponent<Graphic>(out var marker))
                    marker.color = weakPoint ? new Color(1, .78f, .28f) : Color.white;
                hitmarkerCanvasGroup.alpha = 1f;
            }
        }

        // 체력이 바뀔 때 호출해 체력바 갱신
        public void UpdateHealthUI(float currentHealth, float maxHealth)
        {
            if (healthSlider != null)
            {
                healthSlider.value = currentHealth / maxHealth;
            }
        }

        // 적 처치 시 점수를 더하고 표시 갱신
        public void AddScore(int amount)
        {
            if (isGameOver) return;
            score += amount;
            UpdateScoreUI();
            if (RogueliteGame.Instance != null) RogueliteGame.Instance.AwardKill(amount);
        }

        private void UpdateScoreUI()
        {
            if (scoreText != null)
            {
                scoreText.text = $"SCORE: {score}";
            }
        }

        // 시간을 멈추고 게임오버 화면과 최종 점수 표시
        public void OnPlayerDeath()
        {
            if (RogueliteGame.Instance != null) { RogueliteGame.Instance.PlayerDied(); return; }
            isGameOver = true;
            Time.timeScale = 0f;

            if (audioSource != null)
            {
                audioSource.Stop();
                audioSource.volume = gameOverSoundVolume;
                if (gameOverSound != null)
                {
                    audioSource.PlayOneShot(gameOverSound);
                }
            }

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }

            if (finalScoreText != null)
            {
                finalScoreText.text = $"FINAL SCORE\n{score}";
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public bool IsGameOver()
        {
            return isGameOver || (RogueliteGame.Instance != null && RogueliteGame.Instance.State == ExpeditionState.Dead);
        }

        // 시간을 정상으로 돌리고 현재 씬을 다시 불러옴
        public void RestartGame()
        {
            if (RogueliteGame.Instance != null) { RogueliteGame.Instance.ReturnToHub(false); return; }
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
