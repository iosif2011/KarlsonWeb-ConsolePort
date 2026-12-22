using UnityEngine;
public class Barrel : MonoBehaviour
{
    private bool done;
    private void OnCollisionEnter(Collision other) { if (other.gameObject.layer == LayerMask.NameToLayer("Bullet")) Detonate(other.gameObject.GetComponent<Bullet>()); }
    private void OnTriggerEnter(Collider other) { if (other.gameObject.layer == LayerMask.NameToLayer("Bullet")) Detonate(other.GetComponent<Bullet>()); }
    private void Detonate(Bullet bullet)
    {
        if (done) return;
        done = true;
        if (PrefabManager.Instance != null && PrefabManager.Instance.explosion != null)
        {
            GameObject fx = Instantiate(PrefabManager.Instance.explosion, transform.position, Quaternion.identity);
            Explosion explosion = fx.GetComponentInChildren<Explosion>();
            if (explosion != null && bullet != null) explosion.player = bullet.player;
        }
        Destroy(gameObject);
    }
}
