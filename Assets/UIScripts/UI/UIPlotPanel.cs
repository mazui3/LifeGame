using System;
using System.Collections;
using cfg.Data;
using cfg.Enum;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIPlotPanelData : UIPanelData
	{
		public PlotConfig Config;
		public Action OnFinished;
	}

	// 剧情演出：一张背景图 + 一句句文字，点NextButton前进。
	// 文字效果(Fade/TypeWriter/Wiggle)全部基于TMP原生能力，不依赖插件
	public partial class UIPlotPanel : UIPanel
	{
		[Header("演出参数")]
		[SerializeField] private float fadeInDuration = 0.5f;    // Fade效果的淡入时长
		[SerializeField] private float typeCharInterval = 0.04f; // TypeWriter每个字的间隔
		[SerializeField] private float wiggleAmplitude = 3f;     // Wiggle抖动幅度（像素）
		[SerializeField] private float wiggleFrequency = 12f;

		private bool _lineEffectDone; // 当前这句的效果播完了没
		private bool _skipRequested;  // 效果没播完时点了下一步：立刻播完
		private bool _advanceRequested;

		private Coroutine _wiggleRoutine;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIPlotPanelData ?? new UIPlotPanelData();

			NextButton.onClick.RemoveAllListeners();
			NextButton.onClick.AddListener(OnNextClicked);
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			if (uiData is UIPlotPanelData newData) mData = newData;

			if (mData.Config == null)
			{
				Debug.LogWarning("[UIPlotPanel] 没有剧情数据，直接关闭");
				Finish();
				return;
			}

			StartCoroutine(PlayRoutine(mData.Config));
		}

		// 效果没播完时点击 = 立刻播完；播完了点击 = 进入下一句
		private void OnNextClicked()
		{
			if (!_lineEffectDone) _skipRequested = true;
			else _advanceRequested = true;
		}

		private IEnumerator PlayRoutine(PlotConfig config)
		{
			foreach (var line in config.Plots)
			{
				StopWiggle();

				// 背景留空表示沿用上一句，所以整段剧情只在第一句配一次就行
				if (!string.IsNullOrEmpty(line.Background))
				{
					var sprite = Resources.Load<Sprite>(line.Background);
					if (sprite != null)
					{
						BackgroundImage.sprite = sprite;
						BackgroundImage.enabled = true;
					}
					else
					{
						Debug.LogWarning($"[UIPlotPanel] 加载不到背景图: {line.Background}");
					}
				}

				ApplyAnchor(line.Anchor);
				PlotText.text = line.Text;

				yield return PlayLineEffect(line.Display);
				yield return WaitForAdvance();
			}

			Finish();
		}

		private IEnumerator PlayLineEffect(DisplayType display)
		{
			_lineEffectDone = false;
			_skipRequested = false;

			switch (display)
			{
				case DisplayType.TypeWriter:
					yield return TypeWriterRoutine();
					break;
				case DisplayType.Fade:
					yield return FadeInRoutine();
					break;
				case DisplayType.Wiggle:
					// 抖动是持续效果，不阻塞流程：显示出来就可以点下一句了
					ShowTextInstantly();
					_wiggleRoutine = StartCoroutine(WiggleRoutine());
					break;
				default:
					ShowTextInstantly();
					break;
			}

			_lineEffectDone = true;
		}

		private void ShowTextInstantly()
		{
			PlotText.alpha = 1f;
			PlotText.maxVisibleCharacters = int.MaxValue;
		}

		// 一个字一个字显示：TMP的maxVisibleCharacters天生支持
		private IEnumerator TypeWriterRoutine()
		{
			PlotText.alpha = 1f;
			PlotText.ForceMeshUpdate();

			int total = PlotText.textInfo.characterCount;
			PlotText.maxVisibleCharacters = 0;

			for (int i = 0; i <= total; i++)
			{
				if (_skipRequested) break; // 玩家点了：直接显示全部
				PlotText.maxVisibleCharacters = i;
				yield return new WaitForSeconds(typeCharInterval);
			}

			PlotText.maxVisibleCharacters = total;
		}

		private IEnumerator FadeInRoutine()
		{
			PlotText.maxVisibleCharacters = int.MaxValue;

			float elapsed = 0f;
			while (elapsed < fadeInDuration && !_skipRequested)
			{
				elapsed += Time.deltaTime;
				PlotText.alpha = Mathf.Clamp01(elapsed / fadeInDuration);
				yield return null;
			}
			PlotText.alpha = 1f;
		}

		// 逐字抖动：直接改TMP生成的顶点，每个字用不同相位，看起来才不是整块在晃
		private IEnumerator WiggleRoutine()
		{
			PlotText.ForceMeshUpdate();

			var textInfo = PlotText.textInfo;
			var baseVertices = new Vector3[textInfo.meshInfo.Length][];
			for (int i = 0; i < textInfo.meshInfo.Length; i++)
			{
				baseVertices[i] = (Vector3[])textInfo.meshInfo[i].vertices.Clone();
			}

			while (true)
			{
				for (int i = 0; i < textInfo.characterCount; i++)
				{
					var charInfo = textInfo.characterInfo[i];
					if (!charInfo.isVisible) continue;

					int meshIndex = charInfo.materialReferenceIndex;
					int vertexIndex = charInfo.vertexIndex;

					// 每个字给一个不同的相位，抖动才有"生命感"
					float phase = Time.time * wiggleFrequency + i * 0.7f;
					var offset = new Vector3(Mathf.Sin(phase) * wiggleAmplitude,
											 Mathf.Cos(phase * 1.3f) * wiggleAmplitude, 0f);

					var target = textInfo.meshInfo[meshIndex].vertices;
					var source = baseVertices[meshIndex];
					for (int v = 0; v < 4; v++)
					{
						target[vertexIndex + v] = source[vertexIndex + v] + offset;
					}
				}

				for (int i = 0; i < textInfo.meshInfo.Length; i++)
				{
					textInfo.meshInfo[i].mesh.vertices = textInfo.meshInfo[i].vertices;
					PlotText.UpdateGeometry(textInfo.meshInfo[i].mesh, i);
				}

				yield return null;
			}
		}

		private void StopWiggle()
		{
			if (_wiggleRoutine == null) return;

			StopCoroutine(_wiggleRoutine);
			_wiggleRoutine = null;
		}

		private IEnumerator WaitForAdvance()
		{
			_advanceRequested = false;
			while (!_advanceRequested) yield return null;
		}

		// 文字锚点：配表里的PlotAnchorType映射成RectTransform的锚点+轴心
		private void ApplyAnchor(PlotAnchorType anchor)
		{
			var rect = PlotText.rectTransform;
			Vector2 anchorPoint = GetAnchorPoint(anchor);

			rect.anchorMin = anchorPoint;
			rect.anchorMax = anchorPoint;
			rect.pivot = anchorPoint;
			rect.anchoredPosition = Vector2.zero;

			PlotText.alignment = GetAlignment(anchor);
		}

		private Vector2 GetAnchorPoint(PlotAnchorType anchor)
		{
			switch (anchor)
			{
				case PlotAnchorType.TopLeft: return new Vector2(0f, 1f);
				case PlotAnchorType.TopCenter: return new Vector2(0.5f, 1f);
				case PlotAnchorType.TopRight: return new Vector2(1f, 1f);
				case PlotAnchorType.BottomLeft: return new Vector2(0f, 0f);
				case PlotAnchorType.BottomCenter: return new Vector2(0.5f, 0f);
				case PlotAnchorType.BottomRight: return new Vector2(1f, 0f);
				default: return new Vector2(0.5f, 0.5f); // Center
			}
		}

		private TextAlignmentOptions GetAlignment(PlotAnchorType anchor)
		{
			switch (anchor)
			{
				case PlotAnchorType.TopLeft: return TextAlignmentOptions.TopLeft;
				case PlotAnchorType.TopCenter: return TextAlignmentOptions.Top;
				case PlotAnchorType.TopRight: return TextAlignmentOptions.TopRight;
				case PlotAnchorType.BottomLeft: return TextAlignmentOptions.BottomLeft;
				case PlotAnchorType.BottomCenter: return TextAlignmentOptions.Bottom;
				case PlotAnchorType.BottomRight: return TextAlignmentOptions.BottomRight;
				default: return TextAlignmentOptions.Center;
			}
		}

		// 播完（或异常）只负责通知，不自己关闭：
		// 关面板的时机由PlotSystem控制在黑幕全黑的那一刻，否则会闪出底下的地图
		private void Finish()
		{
			var callback = mData.OnFinished;
			mData.OnFinished = null;
			callback?.Invoke();
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			StopAllCoroutines();
			_wiggleRoutine = null;
		}
	}
}
