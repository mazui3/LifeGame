using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:1ac0c004-a79c-4ed3-9d2a-ddf6c7850a97
	public partial class UIGoalPanel
	{
		public const string Name = "UIGoalPanel";
		
		[SerializeField]
		public TMPro.TextMeshProUGUI TheGoal;
		[SerializeField]
		public TMPro.TextMeshProUGUI GoalExplanation;
		[SerializeField]
		public RectTransform GoalForSelect;
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		
		private UIGoalPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			TheGoal = null;
			GoalExplanation = null;
			GoalForSelect = null;
			BackBtn = null;
			
			mData = null;
		}
		
		public UIGoalPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIGoalPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIGoalPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
