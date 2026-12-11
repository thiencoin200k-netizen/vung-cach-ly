using UnityEngine;

namespace VungCachLy
{
    public sealed class VCLInteractable : MonoBehaviour
    {
        public string interactionId;
        public bool state = true;
        public bool isDoor;
        public VCLHomeAction household;
        public float closedDelta;
        public Light targetLight;
        public GameObject water;
        public string inspection;
        public float width;
        public AudioClip latch;
        bool rotationsReady;
        Coroutine animationRoutine;
        Quaternion openRotation;
        Quaternion closedRotation;
        float tween;
        Quaternion fromRotation;

        void Awake() { CacheDoor(); }
        void CacheDoor()
        {
            if(rotationsReady)return;
            rotationsReady=true;
            openRotation = transform.localRotation;
            closedRotation = Quaternion.Euler(0, closedDelta, 0) * openRotation;
        }
        public void SetState(bool enabled, bool animate)
        {
            state = enabled;
            if (household) { household.Apply(enabled,animate); return; }
            if (isDoor)
            {
                CacheDoor();
                if(animationRoutine!=null) StopCoroutine(animationRoutine);
                if(animate && latch) AudioSource.PlayClipAtPoint(latch,transform.position,.38f);
                fromRotation = transform.localRotation;
                tween = animate ? .32f : 0;
                if (!animate) transform.localRotation = state ? openRotation : closedRotation;
                else animationRoutine=StartCoroutine(AnimateDoor());
            }
            if (targetLight) targetLight.enabled = enabled;
            if (water) water.SetActive(enabled);
        }
        System.Collections.IEnumerator AnimateDoor()
        {
            while(tween>0)
            {
            tween = Mathf.Max(0, tween - Time.deltaTime);
            float ratio = .5f - .5f * Mathf.Cos((1 - tween / .32f) * Mathf.PI);
            transform.localRotation = Quaternion.Slerp(fromRotation, state ? openRotation : closedRotation, ratio);
                yield return null;
            }
            animationRoutine=null;
        }
        public bool Obstructed()
        {
            if (household) return household.Obstructed(!state);
            if (!isDoor) return false;
            if (tween > 0) return true;
            foreach (var actor in VCLSession.Instance.Players.Values)
            {
                Vector3 relative = actor.transform.position - transform.position;
                if (relative.y < -1.7f || relative.y > 2.12f) continue;
                Vector3 point = new Vector3(actor.transform.position.x, transform.position.y, actor.transform.position.z);
                for (int i = 0; i <= 12; i++)
                {
                    Quaternion rotation = Quaternion.Slerp(closedRotation, openRotation, i / 12f);
                    // Door leaf bounds are local to the imported mesh, including handedness conversion.
                    var filter = GetComponent<MeshFilter>();
                    if (!filter) continue;
                    Vector3 tip = transform.position + rotation * Vector3.Scale(filter.sharedMesh.bounds.center * 2, transform.lossyScale);
                    Vector3 line = tip - transform.position;
                    float t = Mathf.Clamp01(Vector3.Dot(point - transform.position, line) / Mathf.Max(line.sqrMagnitude, .001f));
                    if (Vector3.Distance(point, transform.position + line * t) < .27f) return true;
                }
            }
            return false;
        }
        public string Prompt()
        {
            if (household) return state ? household.whenOn : household.whenOff;
            if (!string.IsNullOrEmpty(inspection)) return interactionId == "Computer" ? "Đọc bản tin" : "Xem kiện hàng";
            if (isDoor) return (state ? "Đóng " : "Mở ") + (interactionId == "ApartmentDoor" ? "cửa căn 0603" : interactionId == "BathroomDoor" ? "cửa phòng tắm" : "cửa thoát hiểm");
            return interactionId == "Tap" ? (state ? "Khóa vòi nước" : "Mở vòi nước") : (state ? "Tắt đèn phòng" : "Bật đèn phòng");
        }
    }
}
