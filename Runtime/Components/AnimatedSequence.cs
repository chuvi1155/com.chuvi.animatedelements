using UnityEngine;
using System.Collections;
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine.UI;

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

    byte[] rawData = null;
    Texture2D rawTex = null;
    Sprite rawSprite = null;
    int countRawFrame = 0;
    MemoryStream ms = null;
    BinaryReader reader = null;
    int currentRawIndex = -1;
    [SerializeField] ActionOnFrame onActionFrameEvent;

    RawDataInfo[] rawDataInfo;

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

    public void InitRawData(bool force = false)
    {
        if ((rawData == null || force) && File.Exists(RawFileName))
        {
            rawData = File.ReadAllBytes(RawFileName);
            if (rawData.Length > 12)
            {
                _InitRawData();
            } 
        }
        else if(rawDataAsset != null)
        {
            rawData = new byte[rawDataAsset.rawData.Length];
            Array.Copy(rawDataAsset.rawData, rawData, rawDataAsset.rawData.Length);
            if (rawData.Length > 12)
            {
                if(ms == null || reader == null || force)
                {
                    _InitRawData();
                }
            }
        }
    }
    void _InitRawData()
    {
        countRawFrame = BitConverter.ToInt32(rawData, 0);
        rawDataInfo = new RawDataInfo[countRawFrame];
        int w = BitConverter.ToInt32(rawData, 4);
        int h = BitConverter.ToInt32(rawData, 8);
        if (rawTex != null)
            UnityEngine.Object.DestroyImmediate(rawTex);
        rawTex = new Texture2D(w, h);
        rawTex.name = "raw texture-" + mainTransform.name;
        rawSprite = Sprite.Create(rawTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        rawSprite.name = "raw sprite-" + mainTransform.name;
        List<byte> list = new List<byte>(rawData);
        list.RemoveRange(0, 12);
        rawData = list.ToArray();

        int n = 0;
        int indx = 0;
        while(n < rawData.Length)
        {
            var len = BitConverter.ToInt32(rawData, n);
            rawDataInfo[indx++] = new RawDataInfo { pos = n + 4, length = len };
            n += 4 + len;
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
        if (image == null && sprite == null) return;
        if ((PlayRaw && rawData == null) || (!PlayRaw && (frameAnimation == null || frameAnimation.Length == 0))) return;
        if (PlayRaw)
        {
            int num = (int)(curveValue * (countRawFrame));
            num = Mathf.Clamp(num, 0, countRawFrame - 1);
            if (currentRawIndex != num)
            {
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
        rawData = null;
        if (reader != null)
            reader.Dispose();
        if (ms != null)
            ms.Dispose();
        reader = null;
        ms = null;
    }

    [System.Serializable]
    public class ActionOnFrame : UnityEngine.Events.UnityEvent<int>
    { }

    struct RawDataInfo
    {
        public int pos;
        public int length;
    }
}
