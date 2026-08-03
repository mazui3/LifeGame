using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:c11ad3c0-5e66-4162-9c96-be2faf34da96
	public partial class UINewCharacterPanel
	{
		public const string Name = "UINewCharacterPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Character;
		[SerializeField]
		public UnityEngine.UI.Image Major;
		[SerializeField]
		public TMPro.TMP_Dropdown MajorDropdown;
		[SerializeField]
		public UnityEngine.UI.Image LifeGoal;
		[SerializeField]
		public TMPro.TMP_Dropdown LifeGoalDropdown;
		[SerializeField]
		public UnityEngine.GameObject UserName;
		[SerializeField]
		public TMPro.TMP_InputField NameInput;
		[SerializeField]
		public UnityEngine.GameObject Hairstyle;
		[SerializeField]
		public RectTransform HairstyleOptions;
		[SerializeField]
		public UnityEngine.GameObject Outfit;
		[SerializeField]
		public RectTransform OutfitOptions;
		
		private UINewCharacterPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Character = null;
			Major = null;
			MajorDropdown = null;
			LifeGoal = null;
			LifeGoalDropdown = null;
			UserName = null;
			NameInput = null;
			Hairstyle = null;
			HairstyleOptions = null;
			Outfit = null;
			OutfitOptions = null;
			
			mData = null;
		}
		
		public UINewCharacterPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UINewCharacterPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UINewCharacterPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
