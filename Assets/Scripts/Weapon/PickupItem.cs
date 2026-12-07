using UnityEngine;

namespace FPSGame
{
    // 접촉 시 체력·탄약과 함께 스태미너를 보충
    public class PickupItem : MonoBehaviour
    {
        public enum PickupType { Health, Ammo, Supply }
        
        [Header("Pickup Setup")]
        public PickupType type;
        public float value = 30f;
        public float healthValue = 15f;
        public float ammoValue = 0.2f;
        public float staminaValue = 35f;

        [Header("Visual Effects")]
        public float rotationSpeed = 90f;
        public float bobbingSpeed = 2f;
        public float bobbingAmount = 0.15f;
        public float lifetime = 15f;

        private Vector3 startPos;
        bool collected;
        static Material flashMaterial;

        // 획득하지 않은 아이템은 일정 시간이 지나면 제거
        void Start()
        {
            startPos = transform.position;
            Destroy(gameObject, lifetime);
        }

        // 회전 + 부유 애니메이션
        void Update()
        {
            transform.Rotate(Vector3.up * rotationSpeed * Time.deltaTime, Space.World);

            Vector3 tempPos = startPos;
            tempPos.y += Mathf.Sin(Time.time * bobbingSpeed) * bobbingAmount;
            transform.position = tempPos;
        }

        // 플레이어 접촉 시 타입별 보급 처리
        void OnTriggerEnter(Collider other)
        {
            if (collected) return;
            if (other.CompareTag("Player"))
            {
                PlayerController player = other.GetComponentInParent<PlayerController>();
                if (player == null || player.IsDead) return;

                bool pickedUp = false;

                if (type == PickupType.Health)
                {
                    player.RestoreHealth(value);
                    pickedUp = true;
                }
                else if (type == PickupType.Ammo)
                {
                    if (WeaponManager.Instance != null)
                    {
                        WeaponManager.Instance.RefillAllReserveAmmo(value);
                        pickedUp = true;
                    }
                }
                else if (type == PickupType.Supply)
                {
                    player.RestoreHealth(healthValue);
                    if (WeaponManager.Instance != null)
                    {
                        WeaponManager.Instance.RefillAllReserveAmmo(ammoValue);
                    }
                    pickedUp = true;
                }

                if (pickedUp)
                {
                    collected = true;
                    player.RestoreStamina(staminaValue);
                    DungeonAudio.Current?.Play(DungeonSound.Supply, .61f);
                    PlayPickupEffect();
                    Destroy(gameObject);
                }
            }
        }

        // 획득 이펙트
        private void PlayPickupEffect()
        {
            GameObject flash = new GameObject("PickupFlash");
            flash.transform.position = transform.position;

            ParticleSystem ps = flash.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startSize = 0.15f;
            main.startSpeed = 3f;
            main.startLifetime = 0.25f;
            main.duration = 0.2f;
            main.loop = false;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, 15));

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            var renderer = flash.GetComponent<ParticleSystemRenderer>();
            if (flashMaterial == null) flashMaterial = new Material(Shader.Find("Sprites/Default"));
            renderer.sharedMaterial = flashMaterial;
            
            Color particleColor = Color.cyan;
            if (type == PickupType.Health) particleColor = Color.green;
            else if (type == PickupType.Supply) particleColor = new Color(1f, 0.6f, 0f);
            
            main.startColor = particleColor;

            ps.Play();
        }
    }
}
