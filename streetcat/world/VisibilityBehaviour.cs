
using System.Collections;
using Objects;
using UnityEngine;


public class VisibilityBehaviour : MonoBehaviour
{
    private OmniBehaviour _omniBehaviour;
    
    private Transform _target;
    private Transform _myTransform;
    private VisibilityOptimizationSettings _settings;
    private float _refreshRate = 1f;
    private float _rate => 1f / _refreshRate;
    private IEnumerator _checkingCoroutine;
    private float _newMin = 10f;

    private Vector3 MyPosition => _myTransform? _myTransform.position : transform.position ;

    public void Initialise(Transform _transform)
    {
        _myTransform = _transform;

        GetOmniComponent();
        InitialiseVisibility();
    }

    private void GetOmniComponent()
    {
        _omniBehaviour = GetComponent<OmniBehaviour>();
    }

    public void InitialiseVisibility()
    {
        _settings = GameManager.Instance.settings.visibilityOptimizationSettings;
        _target = Player.Instance.transform;
        GetMinRange();
        CheckVisibility();
        _refreshRate = _settings.refreshRate;
        StartCheckingCoroutine();
    }
    float GetMinRange()
    {
        float height = Screen.height;
        float width = Screen.width;
        Camera cam = Camera.main;

        Vector3 begin = Vector3.zero;
        Vector3 end = Vector3.zero;
        Vector3 reference = cam.WorldToViewportPoint(_target.position);
        if (height > width) 
        {
            reference.x = 0;
            reference.y = 0;
            begin = cam.ViewportToWorldPoint(reference);
            reference.y = 1;
            end = cam.ViewportToWorldPoint(reference);
            
        }
        _newMin = Vector3.Distance(begin, end) * 2;
        return _newMin;
    }
    public void StartCheckingCoroutine()
    {
        if (_checkingCoroutine != null) return;
        _checkingCoroutine = VisibilityCheker();
        StartCoroutine(_checkingCoroutine);
    }
    public void StopCheckingCoroutine()
    {
        if (_checkingCoroutine == null) return;
        StopCoroutine(_checkingCoroutine);
    }

    
    public void CheckVisibility()
    {
        var dist = GetDistance(MyPosition);
        SendVisibilityInfoToOmni(dist);
    }

    private void SendVisibilityInfoToOmni(float dist)
    {
        if (IsVisible(dist)) _omniBehaviour.OnVisible();
        else _omniBehaviour.OnInvisible();
    }

    float GetRefreshTime(Vector3 objectTransform)
    {
        float dist = GetDistance(objectTransform) - _newMin;
        float playerSpeed = GameManager.Instance.settings.PlayerMovementSpeed;
        
        return (dist / playerSpeed) * _rate;
    }
    float GetDistance(Vector3 objectTransform)
    {
        return Vector3.Distance(objectTransform, _target.position);
    }

    bool IsVisible(float value)
    {
        return value <= (_newMin + (_newMin * _settings.minDistanceMargin));
    }
    IEnumerator VisibilityCheker()
    {
        float posibbleRefreshTime = GetRefreshTime(transform.position);
        float timer = 0f;
        while (true)
        {
            timer += Time.deltaTime;
            if (timer >= posibbleRefreshTime)
            {
                posibbleRefreshTime = GetRefreshTime(transform.position);
                timer = 0;
                CheckVisibility();
            }
            yield return new WaitForEndOfFrame();
        }
    }
}
