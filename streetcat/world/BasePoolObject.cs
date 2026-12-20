using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BasePoolObject<T> : MonoBehaviour
{
    public static BasePoolObject<T> instance;
    protected Dictionary<string, List<T>> pool = new Dictionary<string, List<T>>();
    public Transform parent;
    protected virtual void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Destroy(gameObject); // Destroy any additional instances
        }
        ObjectPooling.clearPool += ClearPool;
    }

    protected virtual void BuildDictionary(string key)
    {
        if (pool.ContainsKey(key) == false)
        {
            List<T> temp = new List<T>();
            pool.Add(key, temp);
        }
        if (parent == null) parent = transform;
    }
    public virtual T CheckPoolForObject(T prefab, string name)
    {
        if (pool.Count == 0 || pool.ContainsKey(name) == false)
        {
            BuildDictionary(name);
        }
        return GetPoolObject(prefab, name);
    }
    protected virtual T GetPoolObject(T prefab, string name)
    {
        var particleCount = pool[name].Count;
        T poolObject;
        if (particleCount > 0)
        {
            poolObject = pool[name][0];
            pool[name].Remove(poolObject);
        }
        else
        {
            if (prefab == null)
            {
                return default(T);
            }
            poolObject = CreateNewObject(prefab);
        }
        return poolObject;
    }
    public void ReturnPool(T prefab, string name)
    {
        pool[name].Add(prefab);
    }
    protected virtual T CreateNewObject(T prefab)
    {
        if (prefab != null)
        {
            //var tmp = prefab as GameObject;
            //var created = Instantiate(tmp, parent);
            //created.name = tmp.name;
            //return created.GetComponent<T>();
            //Component original = (Component)Convert.ChangeType(prefab, typeof(T));
            //Component instance = Instantiate(original);
            //instance.gameObject.name = original.gameObject.name;
            //return (T)Convert.ChangeType(instance, typeof(T));
            var tmp = prefab as GameObject;
            var created = (new GameObject(tmp.name, typeof(T)));
            created.transform.parent = parent;
            return created.GetComponent<T>();
        }
        return default(T);
    }
    public virtual void ClearPool()
    {
        foreach (var pair in pool)
        {
            foreach (T item in pair.Value)
            {
                if (item is MonoBehaviour monoBehaviour)
                {
                    Destroy(monoBehaviour.gameObject);
                }
            }
            pair.Value.Clear();
        }
    }

    protected virtual void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}