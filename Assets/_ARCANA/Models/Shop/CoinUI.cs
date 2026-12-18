
using UnityEngine;
using TMPro;

public class CoinUI : MonoBehaviour
{
    [Header("Coin Display")]
    public TMP_Text coinText;

    [Header("Coin Icon")]
    public GameObject coinIcon;

    private void Start()
    {
        UpdateCoinUI();
    }

    private void Update()
    {
        UpdateCoinUI();
    }

    public void UpdateCoinUI()
    {
        if (GameManager.Instance == null)
            return;

        if (coinText != null)
        {
            coinText.text = GameManager.Instance.GetCoins().ToString();
        }
    }
}
