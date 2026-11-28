using UnityEngine;

public class SpecialAttackVfxRunner : MonoBehaviour
{
    [Header("Override Durasi Destroy (Opsional di Prefab VFX)")]
    [Tooltip("Detik ke berapa Prefab VFX langsung di-Destroy setelah muncul (misal animasi 2 detik, isi 1 agar langsung hancur di detik ke-1). Isi 0 jika diatur dari SpiritView atau otomatis.")]
    [SerializeField, Min(0f)] private float _destroyAtSecond = 0f;

    private EnemyController _target;
    private Vector3 _lastKnownTargetPos;
    private float _damage;
    private ElementType _attackerElement;
    private Vector3 _hitSourcePosition;
    private Vector3 _positionOffset;
    private bool _followTarget;
    private float _aoeRadius;
    private float _aoeDamageMultiplier = 1f;

    private float _damageTimer;
    private bool _damageApplied;
    private float _destroyTimer;
    private bool _initialized;

    public void Initialize(
        EnemyController target,
        float damage,
        ElementType attackerElement,
        Vector3 hitSourcePosition,
        Vector3 positionOffset,
        bool followTarget,
        float damageDelay,
        float customDestroyDuration = 0f,
        float aoeRadius = 0f,
        float aoeDamageMultiplier = 1f)
    {
        _target = target;
        _lastKnownTargetPos = target != null ? target.transform.position : (transform.position - positionOffset);
        _damage = damage;
        _attackerElement = attackerElement;
        _hitSourcePosition = hitSourcePosition;
        _positionOffset = positionOffset;
        _followTarget = followTarget;
        _aoeRadius = Mathf.Max(0f, aoeRadius);
        _aoeDamageMultiplier = Mathf.Max(0f, aoeDamageMultiplier);

        _damageTimer = Mathf.Max(0f, damageDelay);
        _damageApplied = false;

        float destroyTime = customDestroyDuration > 0f
            ? customDestroyDuration
            : (_destroyAtSecond > 0f ? _destroyAtSecond : CalculateVfxDuration());

        _destroyTimer = Mathf.Max(0.01f, destroyTime);
        _initialized = true;

        if (_damageTimer <= 0f)
        {
            ApplyDelayedDamage();
        }
    }

    private void Update()
    {
        if (!_initialized || Time.timeScale <= 0f) return;

        if (_target != null && _target.IsAlive)
        {
            _lastKnownTargetPos = _target.transform.position;
            if (_followTarget)
            {
                transform.position = _lastKnownTargetPos + _positionOffset;
            }
        }

        if (!_damageApplied)
        {
            _damageTimer -= Time.deltaTime;
            if (_damageTimer <= 0f)
            {
                ApplyDelayedDamage();
            }
        }

        _destroyTimer -= Time.deltaTime;
        if (_destroyTimer <= 0f)
        {
            if (!_damageApplied)
            {
                ApplyDelayedDamage();
            }

            Destroy(gameObject);
        }
    }

    private void ApplyDelayedDamage()
    {
        if (_damageApplied) return;
        _damageApplied = true;

        Vector3 aoeCenter = (_target != null && _target.IsAlive)
            ? _target.transform.position
            : _lastKnownTargetPos;

        bool hitAnyEnemy = false;

        if (_target != null && _target.IsTargetableBySpirit)
        {
            _target.TakeDamage(_damage, _hitSourcePosition, _attackerElement);
            hitAnyEnemy = true;
        }

        if (_aoeRadius > 0f)
        {
            float splashDamage = _damage * _aoeDamageMultiplier;
            if (splashDamage > 0f && SpiritProjectile.ApplyAreaDamage(aoeCenter, _target, splashDamage, _aoeRadius, _attackerElement))
            {
                hitAnyEnemy = true;
            }
        }

        if (hitAnyEnemy && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySpiritProjectileHit(transform.position);
        }
    }

    private float CalculateVfxDuration()
    {
        float maxDuration = 0f;

        ParticleSystem[] particles = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem ps = particles[i];
            if (ps == null) continue;

            var main = ps.main;
            float startDelay = main.startDelay.constantMax;
            float lifetime = main.startLifetime.constantMax;
            float totalPsDuration = startDelay + main.duration + lifetime;

            if (totalPsDuration > maxDuration)
                maxDuration = totalPsDuration;
        }

        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator anim = animators[i];
            if (anim == null || anim.runtimeAnimatorController == null) continue;

            AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
            for (int c = 0; c < clips.Length; c++)
            {
                if (clips[c] != null && clips[c].length > maxDuration)
                    maxDuration = clips[c].length;
            }
        }

        return maxDuration > 0.05f ? maxDuration + 0.15f : 1.5f;
    }
}