using QFramework;
using UnityEngine;

// 开机黑幕：直接摆在场景里、默认开启，所以从第一帧就挡住画面。
// 为什么不用运行时生成的黑幕？因为那要等代码跑起来，而在此之前相机已经把天空盒画出来了——
// 这几帧的空档只有"编辑器里就存在的物体"能补上。
// 加载流程结束时由LoadingSystem在全黑状态下关掉它
public class StartupCurtain : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    private void Awake()
    {
        this.GetSystem<ScreenTransitionSystem>().RegisterStartupCurtain(gameObject);
    }
}
