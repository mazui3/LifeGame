using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UILoadingPanelData : UIPanelData
	{
		public LoadingType LoadingType = LoadingType.Default;
	}
	public partial class UILoadingPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture()
		{
			return Global.Interface;
		}
		
		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UILoadingPanelData ?? new UILoadingPanelData();
			// please add init code here
		}
		
		protected override void OnOpen(IUIData uiData = null)
		{
			mData = uiData as UILoadingPanelData ?? new UILoadingPanelData();
			if (mData.LoadingType == LoadingType.Init)
			{
				this.GetSystem<LoadingSystem>().LoadFromInit();
			}
				
		}
		
		protected override void OnShow()
		{
		}
		
		protected override void OnHide()
		{
		}
		
		protected override void OnClose()
		{
		}
	}
	
}
