using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:039a8314-905b-472b-ac09-d56bad0775ce
	public partial class UILoadingPanel
	{
		public const string Name = "UILoadingPanel";
		
		
		private UILoadingPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			
			mData = null;
		}
		
		public UILoadingPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UILoadingPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UILoadingPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
