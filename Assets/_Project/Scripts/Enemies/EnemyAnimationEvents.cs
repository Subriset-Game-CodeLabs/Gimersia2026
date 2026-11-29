using UnityEngine;

public class EnemyAnimationEvents : MonoBehaviour
{
    [SerializeField] private EnemyController _controller;

    private void Awake()
    {
        if (_controller == null)
            _controller = GetComponentInParent<EnemyController>();
    }

    // Dipanggil oleh Animation Event tepat pada frame pukulan di clip Attack
    public void OnAttackHit()
    {
        if (_controller == null)
            _controller = GetComponentInParent<EnemyController>();

        if (_controller != null)
            _controller.OnAttackHitAnimationEvent();
    }
}