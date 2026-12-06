using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class RandomizedMotionTrackerController : MonoBehaviour
{
    [Header("UI References")]
    public GameObject trackerUI;
    [Tooltip("Drag your UI Image (Type: Filled, Method: Vertical) here.")]
    public Image verticalFillImage;
    public TextMeshProUGUI promptText;

    [Header("Enemy Blip References (Standalone UI Objects)")]
    [Tooltip("Drag all your standalone enemy blip UI GameObjects (+1, G, -1, etc.) here.")]
    public List<GameObject> enemyBlips = new List<GameObject>();

    [Header("Randomization Settings")]
    [Tooltip("Minimum number of enemies active each time the tracker is raised.")]
    public int minActiveEnemies = 1;
    [Tooltip("Maximum number of enemies active each time the tracker is raised.")]
    public int maxActiveEnemies = 2;

    [Header("Vertical Sweep Settings")]
    [Tooltip("Speed of the vertical fill sweep (cycles per second).")]
    public float verticalSweepSpeed = 0.5f;
    [Tooltip("Match this to your Image's Fill Origin (true = Bottom, false = Top).")]
    public bool sweepBottomToTop = true;
    public float blipDisplayDuration = 0.4f;

    [Header("Animation Settings")]
    public Transform loweredPosition;
    public Transform raisedPosition;
    public float transitionSpeed = 10f;

    private bool isTracking = false;
    private float currentFillAmount = 0f;
    private float previousFillAmount = 0f;

    private List<GameObject> currentActiveBlips = new List<GameObject>();
    private Coroutine transitionCoroutine;
    private Dictionary<GameObject, Coroutine> activeBlipCoroutines = new Dictionary<GameObject, Coroutine>();

    void Start()
    {
        if (loweredPosition != null)
        {
            transform.localPosition = loweredPosition.localPosition;
            transform.localRotation = loweredPosition.localRotation;
        }

        HideAllBlips();

        if (trackerUI != null)
        {
            trackerUI.SetActive(false);
        }

        if (promptText != null)
        {
            promptText.text = "Hold [SPACE] to raise Motion Tracker";
            promptText.gameObject.SetActive(true);
        }
    }

    void Update()
    {
        bool isHoldingSpace = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;

        if (isHoldingSpace != isTracking)
        {
            isTracking = isHoldingSpace;

            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }
            transitionCoroutine = StartCoroutine(AnimateTrackerTransition(isTracking));

            if (promptText != null)
            {
                promptText.gameObject.SetActive(!isTracking);
            }
        }

        if (isTracking)
        {
            HandleVerticalFillAndDetection();
        }
    }

    IEnumerator AnimateTrackerTransition(bool targetState)
    {
        float elapsedTime = 0f;
        float duration = 1f / transitionSpeed;

        Vector3 startPos = transform.localPosition;
        Quaternion startRot = transform.localRotation;

        Vector3 endPos = targetState ? raisedPosition.localPosition : loweredPosition.localPosition;
        Quaternion endRot = targetState ? raisedPosition.localRotation : loweredPosition.localRotation;

        if (targetState)
        {
            HideAllBlips();
            RandomizeActiveEnemies();

            trackerUI.SetActive(true);
            currentFillAmount = 0f;
            previousFillAmount = 0f;
            if (verticalFillImage != null) verticalFillImage.fillAmount = 0f;
        }

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);
            float smoothT = Mathf.Sin(t * Mathf.PI * 0.5f);

            transform.localPosition = Vector3.Lerp(startPos, endPos, smoothT);
            transform.localRotation = Quaternion.Slerp(startRot, endRot, smoothT);

            yield return null;
        }

        transform.localPosition = endPos;
        transform.localRotation = endRot;

        if (!targetState)
        {
            HideAllBlips();
            trackerUI.SetActive(false);
        }
    }

    void RandomizeActiveEnemies()
    {
        currentActiveBlips.Clear();
        if (enemyBlips == null || enemyBlips.Count == 0) return;

        // Build a pool of valid blip objects
        List<GameObject> pool = new List<GameObject>();
        foreach (GameObject blip in enemyBlips)
        {
            if (blip != null) pool.Add(blip);
        }

        if (pool.Count == 0) return;

        int min = Mathf.Clamp(minActiveEnemies, 0, pool.Count);
        int max = Mathf.Clamp(maxActiveEnemies, min, pool.Count);
        int countToActivate = Random.Range(min, max + 1);

        // Pick unique random blips from the pool
        for (int i = 0; i < countToActivate; i++)
        {
            int randomIndex = Random.Range(0, pool.Count);
            currentActiveBlips.Add(pool[randomIndex]);
            pool.RemoveAt(randomIndex);
        }
    }

    void HandleVerticalFillAndDetection()
    {
        if (verticalFillImage == null) return;

        previousFillAmount = currentFillAmount;
        currentFillAmount = Mathf.Repeat(currentFillAmount + verticalSweepSpeed * Time.deltaTime, 1f);
        verticalFillImage.fillAmount = currentFillAmount;

        bool wrappedAround = currentFillAmount < previousFillAmount;
        RectTransform fillRect = verticalFillImage.rectTransform;

        foreach (GameObject blip in currentActiveBlips)
        {
            if (blip == null) continue;

            // Calculate normalized vertical position inside verticalFillImage
            Vector3 localPos = fillRect.InverseTransformPoint(blip.transform.position);
            float normalizedY = Mathf.InverseLerp(fillRect.rect.yMin, fillRect.rect.yMax, localPos.y);
            float targetProgress = sweepBottomToTop ? normalizedY : (1f - normalizedY);

            bool crossed = wrappedAround
                ? (targetProgress >= previousFillAmount || targetProgress <= currentFillAmount)
                : (targetProgress >= previousFillAmount && targetProgress <= currentFillAmount);

            if (crossed)
            {
                TriggerBlip(blip);
            }
        }
    }

    void TriggerBlip(GameObject blipObject)
    {
        if (activeBlipCoroutines.ContainsKey(blipObject) && activeBlipCoroutines[blipObject] != null)
        {
            StopCoroutine(activeBlipCoroutines[blipObject]);
        }

        activeBlipCoroutines[blipObject] = StartCoroutine(FlashBlipRoutine(blipObject));
    }

    IEnumerator FlashBlipRoutine(GameObject blip)
    {
        blip.SetActive(true);
        yield return new WaitForSeconds(blipDisplayDuration);
        blip.SetActive(false);
    }

    void HideAllBlips()
    {
        foreach (Coroutine routine in activeBlipCoroutines.Values)
        {
            if (routine != null) StopCoroutine(routine);
        }
        activeBlipCoroutines.Clear();

        foreach (GameObject blip in enemyBlips)
        {
            if (blip != null) blip.SetActive(false);
        }
    }
}