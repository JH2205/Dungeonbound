using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace FPSGame
{
    // 장착 무기, 무기 교체, 줌, 탄약 UI 관리
    public class WeaponManager : MonoBehaviour
    {
        public static WeaponManager Instance { get; private set; }

        [Header("Weapons Setup")]
        public WeaponController[] weapons;
        public int startingWeaponIndex = 0;
        public Transform weaponHolder;
        public TMP_Text weaponNameText;
        public TMP_Text ammoText;

        [Header("Zoom Config (Sniper Only)")]
        public Camera playerCamera;
        public float defaultFOV = 65f;
        public float sniperZoomFOV = 25f;
        public float zoomSpeed = 10f;

        [Header("Switch Animation Settings")]
        public float switchDuration = 0.15f;
        public float holsterYOffset = -1.0f;

        private int currentWeaponIndex = 0;
        private bool isSwitching = false;
        private Vector3 originalHolderLocalPos;
        private float currentFOV;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        void Start()
        {
            if (weaponHolder != null)
            {
                originalHolderLocalPos = weaponHolder.localPosition;
            }

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }
            if (playerCamera != null)
            {
                currentFOV = playerCamera.fieldOfView;
                defaultFOV = playerCamera.fieldOfView;
            }

            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i] != null)
                {
                    weapons[i].gameObject.SetActive(i == startingWeaponIndex);
                }
            }

            currentWeaponIndex = startingWeaponIndex;
            UpdateWeaponNameUI();
            UpdateAmmoUI();
        }

        void Update()
        {
            if (RogueliteGame.Instance != null && (RogueliteGame.Instance.OverlayOpen || RogueliteGame.Instance.CinematicActive)) return;
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver())
                return;

            HandleWeaponSwitchInput();
            HandleZoomInput();
        }

        // R키, 숫자키, 휠 입력을 매 프레임 확인하는 폴링 방식
        private void HandleWeaponSwitchInput()
        {
            if (isSwitching) return;

            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                ReloadActiveWeapon();
                return;
            }

            int newWeaponIndex = currentWeaponIndex;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) newWeaponIndex = 0;
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) newWeaponIndex = 1;
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) newWeaponIndex = 2;
                else if (Keyboard.current.digit4Key.wasPressedThisFrame) newWeaponIndex = 3;
            }

            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (scroll > 0f)
                {
                    newWeaponIndex = NextOwnedWeapon(-1);
                }
                else if (scroll < 0f)
                {
                    newWeaponIndex = NextOwnedWeapon(1);
                }
            }

            if (newWeaponIndex != currentWeaponIndex && newWeaponIndex >= 0 && newWeaponIndex < weapons.Length && weapons[newWeaponIndex] != null
                && (RogueliteGame.Instance == null || RogueliteGame.Instance.OwnsWeapon(newWeaponIndex)))
            {
                StartCoroutine(SwitchWeaponCoroutine(newWeaponIndex));
            }
        }

        // 저격총 우클릭 시 카메라 FOV를 줄여 확대
        private void HandleZoomInput()
        {
            if (playerCamera == null) return;

            bool isSniperActive = (currentWeaponIndex == 3) && !isSwitching;
            bool isZooming = isSniperActive && Mouse.current != null && Mouse.current.rightButton.isPressed;

            float targetFOV = isZooming ? sniperZoomFOV : defaultFOV;
            bool quickOptic = isSniperActive && RogueliteGame.Instance?.ActiveModification(3) == WeaponModification.QuickOptic;
            currentFOV = Mathf.Lerp(currentFOV, targetFOV, Time.deltaTime * zoomSpeed * (quickOptic ? 1.55f : 1));
            playerCamera.fieldOfView = currentFOV;
        }

        // 무기를 내린 뒤 교체하고 다시 올림
        private IEnumerator SwitchWeaponCoroutine(int targetIndex)
        {
            isSwitching = true;

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = defaultFOV;
                currentFOV = defaultFOV;
            }

            if (weaponHolder != null)
            {
                float elapsed = 0f;
                Vector3 startPos = originalHolderLocalPos;
                Vector3 endPos = originalHolderLocalPos + Vector3.up * holsterYOffset;

                while (elapsed < switchDuration)
                {
                    weaponHolder.localPosition = Vector3.Lerp(startPos, endPos, elapsed / switchDuration);
                    elapsed += Time.deltaTime;
                    yield return null;
                }
                weaponHolder.localPosition = endPos;
            }

            if (weapons[currentWeaponIndex] != null)
                weapons[currentWeaponIndex].gameObject.SetActive(false);

            currentWeaponIndex = targetIndex;

            if (weapons[currentWeaponIndex] != null)
                weapons[currentWeaponIndex].gameObject.SetActive(true);

            UpdateWeaponNameUI();
            UpdateAmmoUI();

            if (weaponHolder != null)
            {
                float elapsed = 0f;
                Vector3 startPos = originalHolderLocalPos + Vector3.up * holsterYOffset;
                Vector3 endPos = originalHolderLocalPos;

                while (elapsed < switchDuration)
                {
                    weaponHolder.localPosition = Vector3.Lerp(startPos, endPos, elapsed / switchDuration);
                    elapsed += Time.deltaTime;
                    yield return null;
                }
                weaponHolder.localPosition = endPos;
            }

            isSwitching = false;
            UpdateAmmoUI();
        }

        private void UpdateWeaponNameUI()
        {
            if (weaponNameText != null)
            {
                if (RogueliteGame.Instance != null && currentWeaponIndex >= 0 && currentWeaponIndex < RogueliteGame.WeaponNames.Length)
                {
                    weaponNameText.text = RogueliteGame.WeaponNames[currentWeaponIndex];
                    return;
                }
                string weaponName = "WEAPON";
                switch (currentWeaponIndex)
                {
                    case 0: weaponName = "PISTOL"; break;
                    case 1: weaponName = "SHOTGUN"; break;
                    case 2: weaponName = "MACHINE GUN"; break;
                    case 3: weaponName = "SNIPER RIFLE"; break;
                }
                weaponNameText.text = weaponName;
            }
        }

        public void UpdateAmmoUI()
        {
            if (ammoText != null)
            {
                WeaponController activeWeapon = null;
                if (weapons != null && currentWeaponIndex >= 0 && currentWeaponIndex < weapons.Length)
                {
                    activeWeapon = weapons[currentWeaponIndex];
                }

                if (activeWeapon != null)
                {
                    if (activeWeapon.IsReloading())
                    {
                        ammoText.text = "RELOADING...";
                    }
                    else
                    {
                        ammoText.SetText("{0} / {1}", activeWeapon.currentClip, activeWeapon.currentReserve);
                    }
                }
                else
                {
                    ammoText.text = "- / -";
                }
            }
        }

        public void ReloadActiveWeapon()
        {
            WeaponController activeWeapon = GetCurrentWeapon();
            if (activeWeapon != null)
            {
                activeWeapon.Reload();
            }
        }

        public void ResetZoom()
        {
            if (playerCamera != null)
            {
                playerCamera.fieldOfView = defaultFOV;
                currentFOV = defaultFOV;
            }
        }

        // 각 무기의 최대 예비 탄약을 기준으로 일정 비율 보충
        public void CollectAmmo(float percent, bool refillAllMagazines = false)
        {
            for (int i = 0; i < weapons.Length; i++)
            {
                var weapon = weapons[i];
                if (weapon == null) continue;
                if (percent > 0)
                    weapon.AddReserveAmmo(Mathf.RoundToInt(weapon.maxReserveAmmo * percent));
                if (refillAllMagazines || i == currentWeaponIndex)
                    weapon.RefillMagazine();
            }
            UpdateAmmoUI();
        }

        int NextOwnedWeapon(int direction)
        {
            int slot = ScrollOrder(currentWeaponIndex);
            for (int i = 1; i <= weapons.Length; i++)
            {
                int index = ScrollOrder((slot + direction * i + weapons.Length) % weapons.Length);
                if (weapons[index] != null && (RogueliteGame.Instance == null || RogueliteGame.Instance.OwnsWeapon(index))) return index;
            }
            return currentWeaponIndex;
        }

        // 숫자 키와 저장 슬롯은 그대로 두고 휠에서 기관총과 샷건의 위치만 바꾼다.
        int ScrollOrder(int index) => weapons.Length > 2 && (index == 1 || index == 2) ? 3 - index : index;

        // 거점에서 구매한 무기를 바로 장착
        public void EquipImmediately(int index)
        {
            if (index < 0 || index >= weapons.Length || (RogueliteGame.Instance != null && !RogueliteGame.Instance.OwnsWeapon(index))) return;
            StopAllCoroutines();
            isSwitching = false;
            if (weaponHolder != null) weaponHolder.localPosition = originalHolderLocalPos;
            for (int i = 0; i < weapons.Length; i++) if (weapons[i] != null) weapons[i].gameObject.SetActive(i == index);
            currentWeaponIndex = index;
            ResetZoom();
            UpdateWeaponNameUI();
            UpdateAmmoUI();
        }

        // 교체 중에는 무기를 반환하지 않아 사격을 막음
        public WeaponController GetCurrentWeapon()
        {
            if (isSwitching) return null;
            
            if (currentWeaponIndex >= 0 && currentWeaponIndex < weapons.Length)
            {
                return weapons[currentWeaponIndex];
            }
            return null;
        }

        public bool IsSwitching()
        {
            return isSwitching;
        }
    }
}
