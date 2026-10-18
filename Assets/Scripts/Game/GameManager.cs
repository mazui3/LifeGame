using System.Collections;
using System.Collections.Generic;
using QFramework;
using QFramework.Example;
using UnityEngine;

public class GameManager : MonoBehaviour, IController
{
    #region Singleton
    // MonoBehaviour不能new：实例由场景里挂着的那份在Awake时自己登记进来
    public static GameManager Instance { get; private set; }
    #endregion

    public IArchitecture GetArchitecture() => Global.Interface;
    void Awake()
    {
        // 场景里意外挂了第二个GameManager时，保留先来的，销毁后来的
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("场景里存在多个GameManager，已销毁多余的一个", gameObject);
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Application.targetFrameRate = 60;

        // 开局不需要黑幕了：地图和角色改成进入UIHomePanel时才加载/显形，
        // 加载流程期间屏幕上本来就没东西可穿帮
    }
    
    // Start is called before the first frame update
    IEnumerator Start()
    {
        yield return ResKit.InitAsync();
        Debug.Log(typeof(QFramework.IRes).GetProperty("Asset"));
        
        Debug.Log("ResKit init finished");
        
        this.GetSystem<GameFlowSystem>().Start();
        yield return UIKit.OpenPanelAsync<UILoadingPanel>(uiData: new UILoadingPanelData { LoadingType = LoadingType.Init });
    }

    // Update is called once per frame
    void Update()
    {
        // gamePlaySystem.UpdateState();
    }
}
