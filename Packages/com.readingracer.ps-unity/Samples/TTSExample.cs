using Rrtf;
using UnityEngine;
using UnityEngine.UI;

public class TTSExample : MonoBehaviour
{
    [SerializeField]
    private Text _word;

    [SerializeField]
    private Text _sentence;

    public void SpeakNoLookupTable()
    {
        //will pass the entire string as is to TTS
        TTS.Speak(_word.text, true);
    }

    public void SpeakWithLookupTable()
    {
        //will use the lookup table
        TTS.Speak(_word.text, false);
    }

    public void UseSpeakSentence()
    {
        //this will attempt to find words
        //that exist in the lookup table in the string
        TTS.SpeakSentence(_sentence.text);
    }

    public void UseSpeakWithNoLookupOnSentence()
    {
        //this will pass the string directly to TTS
        TTS.Speak(_sentence.text, true);
    }

    public void UseSpeakWithLookupOnSentence()
    {
        //this will pass the string directly to TTS
        TTS.Speak(_sentence.text, false);
    }
}
