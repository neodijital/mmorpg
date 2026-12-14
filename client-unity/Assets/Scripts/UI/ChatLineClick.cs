// Sohbet satırına dokununca konuşan kişiye fısıltı başlatır (bkz. ChatPanel).

using UnityEngine;
using UnityEngine.EventSystems;

public class ChatLineClick : MonoBehaviour, IPointerClickHandler
{
    ChatPanel _panel;
    string _name;

    public void Init(ChatPanel panel, string name)
    {
        _panel = panel;
        _name = name;
    }

    public void OnPointerClick(PointerEventData e)
    {
        // Kaydırma hareketini dokunma sanma.
        if (e.dragging) return;
        _panel.StartWhisper(_name);
    }
}
