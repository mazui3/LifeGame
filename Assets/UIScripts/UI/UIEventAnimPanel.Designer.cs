using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:ce77a214-8785-4723-b21e-84d753298fd3
	public partial class UIEventAnimPanel
	{
		public const string Name = "UIEventAnimPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Background;
		[SerializeField]
		public UnityEngine.UI.Image Character;
		[SerializeField]
		public TMPro.TextMeshProUGUI WeekInfo;
		[SerializeField]
		public TMPro.TextMeshProUGUI EventDataName;
		[SerializeField]
		public TMPro.TextMeshProUGUI EventDataIncrease;
		[SerializeField]
		public TMPro.TextMeshProUGUI EventDataDecrease;
		[SerializeField]
		public TMPro.TextMeshProUGUI SuccessFailure;
		[SerializeField]
		public TMPro.TextMeshProUGUI GoalDisplay;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysDate;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysYear;
		
		private UIEventAnimPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Background = null;
			Character = null;
			WeekInfo = null;
			EventDataName = null;
			EventDataIncrease = null;
			EventDataDecrease = null;
			SuccessFailure = null;
			GoalDisplay = null;
			TodaysDate = null;
			TodaysYear = null;
			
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
