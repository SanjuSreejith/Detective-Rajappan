//using UnityEngine;
//using UnityEngine.InputSystem;

//public class DBoardUnloadOnQ : MonoBehaviour
//{
//    private bool isClosing = false;

//    private void Update()
//    {
//        if (isClosing)
//            return;

//        if (Keyboard.current != null &&
//            Keyboard.current.qKey.wasPressedThisFrame)
//        {
//            CloseBoard();
//        }
//    }

//    private void CloseBoard()
//    {
//        if (SceneToggleQ.Instance == null)
//        {
//            Debug.LogWarning(
//                "[DBoardUnloadOnQ] SceneToggleQ instance was not found."
//            );

//            return;
//        }

//        if (!SceneToggleQ.Instance.IsBoardOpen())
//            return;

//        isClosing = true;

//        Debug.Log("[DBoardUnloadOnQ] Requesting board close...");

//        SceneToggleQ.Instance.CloseBoardFromDBoard();
//    }
//}