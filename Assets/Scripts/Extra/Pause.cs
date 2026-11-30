using UnityEngine;

// Reading a note used to hide every enemy (SetActive(false)) and bring them back
// afterwards, which made them vanish and reset their behaviour. Notes now stop
// time instead (see InteractableText), so these hooks only handle the player.
public class Pause : MonoBehaviour
{
    public Movement playerMovement;

    void Start()
    {
        playerMovement = GameObject.FindGameObjectWithTag("Player").GetComponent<Movement>();
    }

    public void InteractableTextShowing() { }

    public void InteractableTextNotShowing()
    {
        playerMovement.enabled = true;
    }
}
