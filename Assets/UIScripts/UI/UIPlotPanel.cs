using System;
using System.Collections;
using System.Text.RegularExpressions;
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

		[Header("雪花屏（{glitch}）")]
		[SerializeField] private float glitchDuration = 0.2f;    // 默认雪花屏时长，表里写{glitch:0.3}可单独覆盖
		[SerializeField] private int glitchNoiseSize = 96;       // 噪点贴图边长，越小越"块状"
		[SerializeField] private float glitchFrameInterval = 0.02f; // 多久换一帧噪点

		// 整行文字正好是 {glitch} 或 {glitch:秒数}（允许前后空白）
		private static readonly Regex GlitchRegex =
			new Regex(@"^\s*\{glitch(?::([\d.]+))?\}\s*$", RegexOptions.IgnoreCase);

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

			// 剧情演出期间的BGM(淡入切过来)
			BgmPlayer.Play("Sound/1 tr1. Pocket Breeze (loop) BPM128");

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

				// {glitch} 行：雪花屏闪一下就自动跳到下一句，不显示文字、不等点击。
				// 用来表现"信号被夺舍→神智回归"这类瞬间断裂，策划在13、14中间单独写一行 {glitch} 即可
				if (TryGetGlitchDuration(line.Text, out float glitchSeconds))
				{
					yield return GlitchRoutine(glitchSeconds);
					continue;
				}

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

		// 文字是不是 {glitch} / {glitch:秒数} 标记。是的话把该用的时长写进seconds
		private bool TryGetGlitchDuration(string text, out float seconds)
		{
			seconds = glitchDuration;
			if (string.IsNullOrEmpty(text)) return false;

			var match = GlitchRegex.Match(text);
			if (!match.Success) return false;

			// 带了冒号参数就用自定义时长，否则用面板上的默认值
			if (match.Groups[1].Success &&
				float.TryParse(match.Groups[1].Value,
					System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out float parsed) &&
				parsed > 0f)
			{
				seconds = parsed;
			}
			return true;
		}

		// TV静电雪花屏：盖一张全屏噪点，逐帧随机换噪点/滚uv/偶尔色偏，到点就撤。
		// 覆盖层运行时生成，不依赖prefab元素，也不需要美术资源
		private IEnumerator GlitchRoutine(float duration)
		{
			var overlay = CreateGlitchOverlay(out RawImage rawImage);
			var noises = BuildNoiseTextures();

			float elapsed = 0f;
			float nextSwap = 0f;
			while (elapsed < duration)
			{
				if (elapsed >= nextSwap)
				{
					rawImage.texture = noises[UnityEngine.Random.Range(0, noises.Length)];

					// 随机平移+放大uv，让静电不规则地滚动跳动
					float scale = UnityEngine.Random.Range(1f, 2.2f);
					rawImage.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, scale, scale);

					// 偶尔来一下粉紫色偏，更像信号失真
					rawImage.color = UnityEngine.Random.value < 0.15f
						? new Color(1f, 0.7f, 0.9f)
						: Color.white;

					nextSwap = elapsed + glitchFrameInterval;
				}

				elapsed += Time.deltaTime;
				yield return null;
			}

			foreach (var tex in noises) Destroy(tex);
			Destroy(overlay);
		}

		// 铺满整个面板、盖在文字和背景之上的噪点层
		private GameObject CreateGlitchOverlay(out RawImage rawImage)
		{
			var go = new GameObject("GlitchOverlay", typeof(RectTransform), typeof(RawImage));
			var rt = go.GetComponent<RectTransform>();
			rt.SetParent(transform, false);
			rt.anchorMin = Vector2.zero;
			rt.anchorMax = Vector2.one;
			rt.offsetMin = Vector2.zero;
			rt.offsetMax = Vector2.zero;
			rt.SetAsLastSibling(); // 盖在最上层

			rawImage = go.GetComponent<RawImage>();
			rawImage.raycastTarget = false; // 别挡住点击
			return go;
		}

		// 做一小撮灰度随机噪点贴图轮换用。Point采样+小尺寸 => 经典的块状静电
		private Texture2D[] BuildNoiseTextures()
		{
			const int count = 8;
			int size = Mathf.Max(8, glitchNoiseSize);
			var textures = new Texture2D[count];

			for (int n = 0; n < count; n++)
			{
				var tex = new Texture2D(size, size, TextureFormat.RGB24, false)
				{
					filterMode = FilterMode.Point,
					wrapMode = TextureWrapMode.Repeat
				};

				var pixels = new Color32[size * size];
				for (int i = 0; i < pixels.Length; i++)
				{
					byte v = (byte)UnityEngine.Random.Range(0, 256);
					pixels[i] = new Color32(v, v, v, 255);
				}

				tex.SetPixels32(pixels);
				tex.Apply();
				textures[n] = tex;
			}

			return textures;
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
