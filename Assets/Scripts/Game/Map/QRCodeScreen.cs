using UnityEngine;
using ZXing;
using ZXing.Common;
using ZXing.QrCode.Internal;

// 挂在地图里的"大屏幕"上：运行时把 https://yourlifehacker.netlify.app/?id=<deviceId>
// 编码成二维码贴到屏幕材质上。deviceId 每台设备不同、且 WebGL/编辑器里取值会变，
// 所以只能运行时现生成、不能美术预烘焙。生成一次后缓存，不每帧重编码。
// 需要工程里先导入 ZXing（Assets/Plugins/zxing.unity.dll）。
[RequireComponent(typeof(Renderer))]
public class QRCodeScreen : MonoBehaviour
{
    [Tooltip("链接模板，{0} 会被替换成 deviceId")]
    [SerializeField] private string urlTemplate = "https://yourlifehacker.netlify.app/?id={0}";

    [Tooltip("编辑器里用这个假 id 预览；留空则用真实 deviceUniqueIdentifier")]
    [SerializeField] private string editorDeviceIdOverride = "34AE5F26174E03FA";

    [Tooltip("贴图边长(像素)。取码模块数的整数倍最清晰")]
    [SerializeField] private int textureSize = 512;

    [Tooltip("四周留白的模块数，低于4很多手机扫不出")]
    [SerializeField] private int quietZoneModules = 4;

    [Tooltip("纠错等级：越高越抗脏污/遮挡，但码越密")]
    [SerializeField] private Ecc errorCorrection = Ecc.Q;

    // ZXing 的 ErrorCorrectionLevel 是类不是枚举，没法直接 SerializeField，自己包一层
    public enum Ecc { L, M, Q, H }

    private Texture2D _texture;

    private void Start()
    {
        Generate();
    }

    // 外部也能手动重建（比如换了 url 之后）
    public void Generate()
    {
        string deviceId = GetDeviceId();
        string content = string.Format(urlTemplate, deviceId);

        _texture = BuildQrTexture(content, textureSize, quietZoneModules, errorCorrection);

        var mat = GetComponent<Renderer>().material; // 实例化材质，别改到共享资源上
        mat.mainTexture = _texture;                   // URP/Unlit 的 _BaseMap 走 mainTexture
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _texture);
        // 自发光屏幕最稳：不吃场景光照和阴影，任意角度对比度都够高
        if (mat.HasProperty("_EmissionMap"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", _texture);
            mat.SetColor("_EmissionColor", Color.white);
        }
    }

    private string GetDeviceId()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(editorDeviceIdOverride)) return editorDeviceIdOverride;
#endif
        string id = SystemInfo.deviceUniqueIdentifier;
        // 某些平台(如WebGL)会返回 "n/a"：此时就别带 ?id= 了，交给模板上游处理
        return id == SystemInfo.unsupportedIdentifier ? string.Empty : id;
    }

    // 直接从 BitMatrix 渲染，自己控制行方向：
    // BitMatrix 的 y=0 是顶行，Unity 贴图 row0 在底部，若直接拷会上下翻转=镜像，手机扫不出。
    // 所以写入时做 (x, height-1-y) 映射把它翻正。
    private static Texture2D BuildQrTexture(string content, int size, int quietZone, Ecc ecc)
    {
        var hints = new System.Collections.Generic.Dictionary<EncodeHintType, object>
        {
            { EncodeHintType.ERROR_CORRECTION, ToZXing(ecc) },
            { EncodeHintType.CHARACTER_SET, "UTF-8" },
            { EncodeHintType.MARGIN, quietZone },
        };

        BitMatrix matrix = new MultiFormatWriter()
            .encode(content, BarcodeFormat.QR_CODE, size, size, hints);

        int w = matrix.Width;
        int h = matrix.Height;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false)
        {
            filterMode = FilterMode.Point, // 模块边缘不要被双线性糊掉
            wrapMode = TextureWrapMode.Clamp,
        };

        var pixels = new Color32[w * h];
        var black = new Color32(0, 0, 0, 255);
        var white = new Color32(255, 255, 255, 255);
        for (int y = 0; y < h; y++)
        {
            int flippedRow = (h - 1 - y) * w;
            for (int x = 0; x < w; x++)
                pixels[flippedRow + x] = matrix[x, y] ? black : white;
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    private static ErrorCorrectionLevel ToZXing(Ecc e)
    {
        switch (e)
        {
            case Ecc.L: return ErrorCorrectionLevel.L;
            case Ecc.M: return ErrorCorrectionLevel.M;
            case Ecc.H: return ErrorCorrectionLevel.H;
            default: return ErrorCorrectionLevel.Q;
        }
    }
}
