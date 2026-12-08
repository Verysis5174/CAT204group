using UnityEngine;
using UnityEngine.Events;

public class FlyerPageController : MonoBehaviour
{
    [Header("传单界面")]
    [SerializeField] private GameObject flyerPanel;
    [SerializeField] private GameObject[] pages;

    [Header("第一次确认时触发")]
    [SerializeField] private UnityEvent onFirstAcknowledge = new UnityEvent();

    [SerializeField] private bool openOnStart = true;

    private int currentPage;
    private bool gameStarted;
    public bool IsOpen
    {
        get { return flyerPanel != null && flyerPanel.activeSelf; }
    }

    private void Start()
    {
        if (openOnStart)
            OpenFlyer();
        else if (flyerPanel != null)
            flyerPanel.SetActive(false);
    }

    public void OpenFlyer()
    {
        if (flyerPanel == null || pages == null || pages.Length == 0)
        {
            Debug.LogError("FlyerPageController 没有设置 Flyer Panel 或 Pages。", this);
            return;
        }

        flyerPanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowPage(0);
    }

    public void NextPage()
    {
        if (pages == null || currentPage >= pages.Length - 1)
            return;

        StationAudio.Play("page", 0.25f);
        ShowPage(currentPage + 1);
    }

    public void Acknowledge()
    {
        if (pages == null || currentPage != pages.Length - 1)
            return;

        StationAudio.Play("button", 0.25f);

        flyerPanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (!gameStarted)
        {
            gameStarted = true;
            onFirstAcknowledge.Invoke();
        }
    }

    private void ShowPage(int pageIndex)
    {
        currentPage = Mathf.Clamp(pageIndex, 0, pages.Length - 1);

        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i] != null)
                pages[i].SetActive(i == currentPage);
        }
    }
}