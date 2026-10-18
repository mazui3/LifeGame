using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:ff1285ea-ca2d-40cb-904e-0b2b14804333
	public partial class UIPromptPanel
	{
		public const string Name = "UIPromptPanel";
		
		
		private UIPromptPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			
			mData = null;
		}
		
		public UIPromptPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIPromptPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIPromptPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
