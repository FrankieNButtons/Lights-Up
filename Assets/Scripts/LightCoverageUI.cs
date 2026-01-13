using TMPro;
using UnityEngine;

public class LightCoverageUI : MonoBehaviour
{
    public TextMeshProUGUI coverageText;
    public CaveLightCoverage coverage;

    void Start()
    {
        if (coverage == null)
            coverage = Object.FindAnyObjectByType<CaveLightCoverage>();
    }

    void Update()
    {
        if (coverageText == null || coverage == null)
            return;

        coverageText.text = $"Lighted Up: {coverage.LitRatio * 100f:0.0}%";
    }
}
