using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuController : MonoBehaviour
{
    public void StartGame()
    {
        SceneManager.LoadScene("Main");
    }

    public void QuitGame()
    {
        Debug.Log("退出游戏");

#if UNITY_EDITOR
        // 编辑器里测试时，停止播放模式，相当于"退出"
        UnityEditor.EditorApplication.isPlaying = false;
#else
        // 打包后真正关闭游戏
        Application.Quit();
#endif
    }
}