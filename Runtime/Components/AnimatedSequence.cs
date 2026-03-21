using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using static SequencesRawData;

[System.Serializable]
public class AnimatedSequence : AnimatedBehaviour
{
    [System.Flags]
    public enum SequenceTypes
    {
        Image = 1 << 0,
        Sprite = 1 << 1,
    }
    public SequenceTypes types = SequenceTypes.Image;
    public Image image;
    public SpriteRenderer sprite;
    public Sprite[] frameAnimation;

    public bool PlayRaw = false;
    public string RawFileName;
    public SequencesRawData rawDataAsset;
    public List<int> actionFrames = new List<int>();

    public bool UseFPS = true;
    public float FPS = 25;

    [SerializeField] ActionOnFrame onActionFrameEvent;

    byte[] rawData = null;
    Texture2D rawTex = null;
    Sprite rawSprite = null;
    int countRawFrame = 0;
    Stream ms = null;
    BinaryReader reader = null;
    int currentRawIndex = -1;
    bool isStreamInit = false;

    SequencesRawData.RawDataInfo[] rawDataInfo;
    static Dictionary<Transform, Sprite> cachedSprite = new Dictionary<Transform, Sprite>();

    public ActionOnFrame OnActionFrameEvent
    {
        get 
        {
            if (onActionFrameEvent == null)
                onActionFrameEvent = new ActionOnFrame();
            return onActionFrameEvent;
        }
    }

    public AnimatedSequence() : base()
    {
    }
    public AnimatedSequence(Transform _mainTransform) : base(_mainTransform)
    {
    }

    public override void ResetInFromState()
    {
        if (!Used) return;
        t = 0;
        onEnded = false;
        InitTransform();
        if (PlayRaw)
        {
            InitRawData();
        }
        if (frameAnimation == null || frameAnimation.Length == 0) return;
        if (image != null) image.sprite = frameAnimation[0];
        if (sprite != null) sprite.sprite = frameAnimation[0];
        if (UseFPS)
            AnimationTime = frameAnimation.Length / FPS;
    }

    public override void ResetInToState()
    {
        if (!Used) return;
        t = 0;
        onEnded = false;
        InitTransform();
        if (PlayRaw)
        {
            InitRawData();
        }
        if (frameAnimation == null || frameAnimation.Length == 0) return;
        if (image != null) image.sprite = frameAnimation[frameAnimation.Length - 1];
        if (sprite != null) sprite.sprite = frameAnimation[frameAnimation.Length - 1];
        if (UseFPS)
            AnimationTime = frameAnimation.Length / FPS;
    }

    public async void InitRawData(bool force = false)
    {
        isStreamInit = false;
        //var sw = System.Diagnostics.Stopwatch.StartNew();
        if ((rawData == null || force) && !string.IsNullOrEmpty(RawFileName))
        {
            var filePath = "";
            if (RawFileName.StartsWith("StreamingAssets"))
            {
                Debug.LogWarning("Loading raw data from StreamingAssets is not supported in WebGL platform!");
                filePath = Path.Combine(Application.streamingAssetsPath, RawFileName.Substring("StreamingAssets/".Length));
            }
            else
                filePath = RawFileName;
            _InitRawDataFS(filePath);
        }
        else if (rawDataAsset != null)
        {
            rawData = rawDataAsset.rawData;
            rawDataInfo = rawDataAsset.rawDataInfo;
            countRawFrame = rawDataAsset.rawDataInfo.Length;
            if (rawData.Length > 12)
            {
                if (ms == null || reader == null || force)
                {
                    _InitRawData(rawDataAsset.width, rawDataAsset.heigth);
                }
            }
        }
        else if(rawData == null)
            Debug.LogError($"NO SEQUENSE DATA ({RawFileName})", mainTransform);

        //Debug.LogWarning("InitRawData " + sw.Elapsed);
        //sw.Stop();
        isStreamInit = true;
    }
    void _InitRawDataFS(string filePath)
    {
        //var sw = System.Diagnostics.Stopwatch.StartNew();

        if (reader != null)
            reader.Dispose();
        if (ms != null)
            ms.Dispose();
        ms = new FileStream(filePath, FileMode.Open);
        reader = new BinaryReader(ms);

        countRawFrame = reader.ReadInt32();
        int w = reader.ReadInt32();
        int h = reader.ReadInt32(); 
        rawDataInfo = new RawDataInfo[countRawFrame];
        int indx = 0;
        while (reader.BaseStream.Position + 4 < reader.BaseStream.Length)
        {
            var len = reader.ReadInt32();
            rawDataInfo[indx++] = new RawDataInfo { pos = (int)reader.BaseStream.Position, length = len };
            reader.BaseStream.Position += len;
        }

        if (!cachedSprite.ContainsKey(mainTransform))
        {
            if (rawTex != null)
                UnityEngine.Object.DestroyImmediate(rawTex);
            rawTex = new Texture2D(w, h);
            rawTex.name = "raw texture-" + mainTransform.name;
            rawSprite = Sprite.Create(rawTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            rawSprite.name = "raw sprite-" + mainTransform.name;
            cachedSprite.Add(mainTransform, rawSprite);
        }
        else
        {
            rawSprite = cachedSprite[mainTransform];
            rawTex = rawSprite.texture;
        }

        if (Exists(SequenceTypes.Image) && image == null) image = mainTransform.GetComponent<Image>();
        if (Exists(SequenceTypes.Sprite) && sprite == null) sprite = mainTransform.GetComponent<SpriteRenderer>();
        if (Exists(SequenceTypes.Image) && image != null) image.sprite = rawSprite;
        if (Exists(SequenceTypes.Sprite) && sprite != null) sprite.sprite = rawSprite;
        //Debug.LogWarning("_InitRawData " + sw.Elapsed);
        //sw.Stop();
    }

    void _InitRawData(int w, int h)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        if (!cachedSprite.ContainsKey(mainTransform))
        {
            if (rawTex != null)
                UnityEngine.Object.DestroyImmediate(rawTex);
            rawTex = new Texture2D(w, h);
            rawTex.name = "raw texture-" + mainTransform.name;
            rawSprite = Sprite.Create(rawTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            rawSprite.name = "raw sprite-" + mainTransform.name;
            cachedSprite.Add(mainTransform, rawSprite);
        }
        else
        {
            rawSprite = cachedSprite[mainTransform];
            rawTex = rawSprite.texture;
        }

        if (reader != null)
            reader.Dispose();
        if (ms != null)
            ms.Dispose();
        ms = new MemoryStream(rawData);
        reader = new BinaryReader(ms);

        if (Exists(SequenceTypes.Image) && image == null) image = mainTransform.GetComponent<Image>();
        if (Exists(SequenceTypes.Sprite) && sprite == null) sprite = mainTransform.GetComponent<SpriteRenderer>();
        if (Exists(SequenceTypes.Image) && image != null) image.sprite = rawSprite;
        if (Exists(SequenceTypes.Sprite) && sprite != null) sprite.sprite = rawSprite;
        Debug.LogWarning("_InitRawData " + sw.Elapsed);
        sw.Stop();
    }

    public bool ConvertSpritesToRaw(out byte[] rawData)
    {
        rawData = null;
        if (frameAnimation != null && frameAnimation.Length > 0)
        {
            using var ms = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(ms);
            try
            {
                writer.Write(frameAnimation.Length);

                int w = frameAnimation[0].texture.width;
                int h = frameAnimation[0].texture.height;

                writer.Write(w);
                writer.Write(h);

                foreach (var frame in frameAnimation)
                {
                    if (frame.texture.isReadable)
                    {
                        int _w = frame.texture.width;
                        int _h = frame.texture.height;
                        if (_w != w || _h != h)
                        {
                            Debug.LogError($"Sprite {frame.name} frames must be one size ({w},{h})");
                            return false;
                        }
                        var rt = RenderTexture.GetTemporary(w, h);
                        Graphics.Blit(frame.texture, rt);
                        RenderTexture.active = rt;
                        Texture2D tex = new Texture2D(w, h);
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        tex.Apply();
                        byte[] data = tex.GetRawTextureData();//asPng ? tex.EncodeToPNG() : tex.EncodeToJPG();
                        writer.Write(data.Length);
                        writer.Write(data);
                        UnityEngine.Object.DestroyImmediate(tex);
                        RenderTexture.ReleaseTemporary(rt);
                    }
                    else
                    {
                        Debug.LogError("Sprite texture is not readable!");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return false;
            }

            rawData = ms.ToArray();
            return true;
        }
        return false;
    }

    protected override object GetFrom()
    {
        return frameAnimation[0];
    }

    protected override object GetTo()
    {
        return frameAnimation[frameAnimation.Length - 1];
    }

    protected override void OnAction(float _time, float curveValue)
    {
        if (Exists(SequenceTypes.Image) && image == null) image = mainTransform.GetComponent<Image>();
        if (Exists(SequenceTypes.Sprite) && sprite == null) sprite = mainTransform.GetComponent<SpriteRenderer>();
        if (image == null && sprite == null)
        {
            t = 0;
            return;
        }
        if (!PlayRaw && (frameAnimation == null || frameAnimation.Length == 0))
        {
            t = 0;
            return;
        }
        if (PlayRaw)
        {
            if (reader == null || !isStreamInit)
            {
                t = 0;
                return;
            }
            int num = (int)(curveValue * (countRawFrame));
            num = Mathf.Clamp(num, 0, countRawFrame - 1);
            if (currentRawIndex != num)
            {
                //Debug.Log(num);
                currentRawIndex = num;
                if (actionFrames.Count == 0)
                    OnActionFrameEvent.Invoke(num);
                else
                {
                    if (actionFrames.Contains(num))
                        OnActionFrameEvent.Invoke(num);
                }

                var data = rawDataInfo[currentRawIndex];

                reader.BaseStream.Position = data.pos;
                var bytes = reader.ReadBytes(data.length);
                rawTex.LoadRawTextureData(bytes);
                rawTex.Apply();
                if (image.sprite != rawSprite)
                    image.sprite = rawSprite;
            }
            return;
        }
        int n = (int)(curveValue * (frameAnimation.Length));
        n = Mathf.Clamp(n, 0, frameAnimation.Length - 1);

        if (actionFrames.Count == 0)
            OnActionFrameEvent.Invoke(n);
        else
        {
            if (actionFrames.Contains(n))
                OnActionFrameEvent.Invoke(n);
        }

        if (Exists(SequenceTypes.Image) && image != null) image.sprite = frameAnimation[n];
        if (Exists(SequenceTypes.Sprite) && sprite != null) sprite.sprite = frameAnimation[n];
    }

    protected override void SetFrom(object from)
    {
        throw new NotImplementedException();
    }

    protected override void SetTo(object to)
    {
        throw new NotImplementedException();
    }

    public bool Exists(SequenceTypes type)
    {
        return (types & type) == type;
    }

    public override void Dispose()
    {
        //rawData = null;
        if (reader != null)
            reader.Dispose();
        if (ms != null)
            ms.Dispose();
        reader = null;
        ms = null;

        if(cachedSprite.ContainsKey(mainTransform) && cachedSprite[mainTransform] != null && cachedSprite[mainTransform].texture != null)
        {
            GameObject.DestroyImmediate(cachedSprite[mainTransform].texture);
            cachedSprite.Remove(mainTransform);
        }
    }

    [System.Serializable]
    public class ActionOnFrame : UnityEngine.Events.UnityEvent<int>
    { }
}
