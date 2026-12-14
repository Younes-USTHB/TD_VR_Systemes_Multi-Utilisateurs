using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// TP1 - B1. Bouton de la zone d'accueil : « Chef d'atelier » ou « Opérateur ».
// À poser sur un cube : il ajoute tout seul un XR Simple Interactable.
// Quand on le sélectionne, il demande le profil au serveur via ProfilJoueur.Local.
[RequireComponent(typeof(XRSimpleInteractable))]
public class BoutonProfil : MonoBehaviour
{
    [SerializeField] Profil profil = Profil.Operateur;

    XRSimpleInteractable interactable;
    Transform etiquette;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        CreerEtiquette();
    }

    void OnEnable() => interactable.selectEntered.AddListener(Appui);
    void OnDisable() => interactable.selectEntered.RemoveListener(Appui);

    // Raccourci de test : en Play, clic droit sur ce composant > « Tester l'appui »
    [ContextMenu("Tester l'appui")]
    void TesterAppui() => Appui(null);

    void Appui(SelectEnterEventArgs args)
    {
        if (ProfilJoueur.Local == null)
        {
            Debug.LogWarning("[Profil] Pas encore connecté : impossible de choisir un profil.");
            return;
        }
        ProfilJoueur.Local.Demander(profil);
    }

    // Texte au-dessus du bouton, tourné vers la caméra
    void CreerEtiquette()
    {
        var go = new GameObject("Etiquette");
        etiquette = go.transform;
        etiquette.position = transform.position + Vector3.up * 0.35f;
        etiquette.SetParent(transform, true);

        var texte = go.AddComponent<TextMeshPro>();
        texte.text = ProfilJoueur.Nom(profil);
        texte.fontSize = 1.2f;
        texte.alignment = TextAlignmentOptions.Center;
        texte.rectTransform.sizeDelta = new Vector2(2f, 0.4f);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null && etiquette != null)
            etiquette.rotation = Quaternion.LookRotation(etiquette.position - cam.transform.position);
    }
}
