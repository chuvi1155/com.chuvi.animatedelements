using System;
using UnityEngine;

[System.Serializable]
public class SequencesRawData : ScriptableObject
{
    [HideInInspector] [SerializeField] public byte[] rawData;

    public int width;
    public int heigth;
    public RawDataInfo[] rawDataInfo;


    private void OnValidate()
    {
        if (rawDataInfo == null || rawDataInfo.Length == 0)
        {
            if(rawData == null || rawData.Length < 12)
            {
                Debug.LogError("Invalid raw data");
                return;
            }
            var countRawFrame = BitConverter.ToInt32(rawData, 0);
            width = BitConverter.ToInt32(rawData, 4);
            heigth = BitConverter.ToInt32(rawData, 8);
            rawDataInfo = new RawDataInfo[countRawFrame];
            int n = 12;
            int indx = 0;
            while (n < rawData.Length)
            {
                var len = BitConverter.ToInt32(rawData, n);
                rawDataInfo[indx++] = new RawDataInfo { pos = n + 4, length = len };
                n += 4 + len;
            }
        }
    }

    [System.Serializable]
    public struct RawDataInfo
    {
        public int pos;
        public int length;
    }
}
