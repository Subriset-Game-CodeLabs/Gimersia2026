using System.Collections.Generic;
using UnityEngine;

public class SpiritProjectile : MonoBehaviour
{
    [SerializeField] private float _speed = 14f;
    [SerializeField] private float _hitRadius = 0.35f;
    [SerializeField] private float _targetHeightOffset = 0.8f;
    [SerializeField] private float _maxLifetime = 5f;
    [SerializeField] private GameObject _hitVfxPrefab;

    private static readonly List<EnemyController> AoeTargetBuffer = new List<EnemyController>(32);

    private EnemyController _target;
    private Vector3 _lastKnownTargetPos;
    private float _damage;
    private ElementType _attackerElement;
    private float _aoeRadius;
    private float _aoeDamageMultiplier = 1f;
    private float _lifetimeTimer;
    private bool _initialized;

    public void Initialize(
        EnemyController target,
        float damage,
        float scaleMultiplier = 1f,
        ElementType attackerElement = ElementType.None,
        float aoeRadius = 0f,
        float aoeDamageMultiplier = 1f)
    {
        _target = target;
        _damage = damage;
        _attackerElement = attackerElement;
        _aoeRadius = Mathf.Max(0f, aoeRadius);
        _aoeDamageMultiplier = Mathf.Max(0f, aoeDamageMultiplier);
        _lifetimeTimer = _maxLifetime;
        _initialized = true;

        transform.localScale *= Mathf.Max(0.1f, scaleMultiplier);

        if (_target != null)
            _lastKnownTargetPos = _target.transform.position + Vector3.up * _targetHeightOffset;
        else
            _lastKnownTargetPos = transform.position + transform.forward * 5f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (!_initialized) return;

        _lifetimeTimer -= Time.deltaTime;
        if (_lifetimeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (_target != null && _target.IsAlive)
        {
            _lastKnownTargetPos = _target.transform.position + Vector3.up * _targetHeightOffset;
        }

        Vector3 toDestination = _lastKnownTargetPos - transform.position;
        float distance = toDestination.magnitude;
        float step = _speed * Time.deltaTime;

        if (distance <= Mathf.Max(_hitRadius, step))
        {
            Impact();
            return;
        }

        Vector3 dir = toDestination / distance;
        transform.position += dir * step;
        transform.rotation = Quaternion.LookRotation(dir);
    }

    private void Impact()
    {
        Vector3 impactCenter = (_target != null && _target.IsAlive)
            ? _target.transform.position
            : transform.position;

        bool hitAnyEnemy = false;

        if (_target != null && _target.IsTargetableBySpirit)
        {
            _target.TakeDamage(_damage, transform.position, _attackerElement);
            hitAnyEnemy = true;
        }

        if (_aoeRadius > 0f)
        {
            float splashDamage = _damage * _aoeDamageMultiplier;
            if (splashDamage > 0f && ApplyAreaDamage(impactCenter, _target, splashDamage, _aoeRadius, _attackerElement))
            {
                hitAnyEnemy = true;
            }
        }

        if (hitAnyEnemy && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySpiritProjectileHit(transform.position);
        }

        if (_hitVfxPrefab != null)
        {
            Instantiate(_hitVfxPrefab, transform.position, Quaternion.identity);
        }

        Destroy(gameObject);
    }

    public static bool ApplyAreaDamage(
        Vector3 center,
        EnemyController excludedPrimaryTarget,
        float damage,
        float radius,
        ElementType attackerElement)
    {
        if (radius <= 0f || damage <= 0f) return false;

        float sqrRadius = radius * radius;
        AoeTargetBuffer.Clear();

        for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
        {
            EnemyController candidate = EnemyController.ActiveEnemies[i];
            if (candidate == null || candidate == excludedPrimaryTarget || !candidate.IsTargetableBySpirit)
                continue;

            float dx = candidate.transform.position.x - center.x;
            float dz = candidate.transform.position.z - center.z;
            if ((dx * dx + dz * dz) <= sqrRadius)
            {
                AoeTargetBuffer.Add(candidate);
            }
        }

        bool hitAny = false;
        for (int i = 0; i < AoeTargetBuffer.Count; i++)
        {
            EnemyController enemy = AoeTargetBuffer[i];
            if (enemy != null && enemy.IsTargetableBySpirit)
            {
                enemy.TakeDamage(damage, center, attackerElement);
                hitAny = true;
            }
        }

        AoeTargetBuffer.Clear();
        return hitAny;
    }
}