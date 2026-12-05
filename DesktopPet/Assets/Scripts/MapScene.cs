using UnityEngine;

/// <summary>
/// 相容保留：舊 -map 啟動已改由 RoomScene 同窗探險（MapExplore）。
/// </summary>
public class MapScene : MonoBehaviour
{
    public static string PendingId = "forge";

    void Start()
    {
        RoomScene.PendingMapId = PendingId;
        gameObject.AddComponent<RoomScene>();
        Destroy(this);
    }
}
