using TMPro;
using UnityEngine;

public class OreBonusUI : MonoBehaviour
{
    public TextMeshProUGUI oreBonusText;
    public GenerateOres ores;

    void Start()
    {
        // auto-find if not assigned
        if (ores == null)
            ores = Object.FindAnyObjectByType<GenerateOres>();
    }

    void Update()
    {
        if (ores != null)
        {
            oreBonusText.text = "Ore Bonus: \n" + ores.getTotalBonus();
        }
    }
}