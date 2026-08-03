using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:dfea9597-1d2b-4580-8447-e11615bacdf3
	public partial class UIEventAnimPanel
	{
		public const string Name = "UIEventAnimPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Background;
		[SerializeField]
		public UnityEngine.UI.Image Character;
		[SerializeField]
		public TMPro.TextMeshProUGUI SumInfo;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysDate;
		
		private UIEventAnimPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Background = null;
			Character = null;
			SumInfo = null;
			TodaysDate = null;
			
			mData = null;
		}
		
		public UIEventAnimPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIEventAnimPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIEventAnimPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
