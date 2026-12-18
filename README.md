<div align="center">

# QuotaBar

**Les quotas de Claude Code et de Codex, d'un coup d'œil, dans la barre des tâches Windows.**

![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?logo=windows11&logoColor=white)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
![Aucune dépendance](https://img.shields.io/badge/d%C3%A9pendances-aucune-2EA043)
![Licence MIT](https://img.shields.io/badge/licence-MIT-yellow)

![QuotaBar : la barre, le panneau de détails et la fenêtre flottante](docs/apercu.png)

</div>

QuotaBar affiche ce qu'il te **reste** sur les limites de 5 heures et de 7 jours de **Claude Code** (en orange) et de **ChatGPT / Codex** (en bleu). Plus besoin d'ouvrir les réglages de chaque appli pour savoir si tu peux lancer une longue session.

## Fonctionnalités

- **Dans la barre des tâches** : quatre petits anneaux à côté de l'horloge, sans fond ni contour. Ils prennent l'apparence de ta barre, qu'elle soit transparente ou non, en thème sombre comme en thème clair.
- **Panneau de détails** : un clic ouvre un panneau en verre acrylique, dans le style des menus de Windows 11. Il affiche le pourcentage restant et l'heure exacte de la prochaine réinitialisation de chaque limite.
- **Fenêtre flottante** : une mini-fenêtre toujours au premier plan, pratique pendant une session de travail. Tu la glisses où tu veux, puis tu peux la figer à sa place. Elle ne prend jamais le focus et n'apparaît pas dans Alt+Tab.
- **Valeurs en direct** : QuotaBar lit les mêmes chiffres que les applis officielles. La consommation faite sur un autre appareil (téléphone, autre PC, web) est donc prise en compte.
- **Actualisation réglable** : de 30 secondes à 10 minutes.
- **Barre masquée automatiquement** : l'indicateur glisse avec la barre des tâches quand elle se cache et reste cliquable dès qu'elle réapparaît.
- **Léger et autonome** : un seul exécutable d'environ 50 Ko, sans installation de SDK ni droits administrateur. Il démarre avec Windows si tu le souhaites.

<table>
<tr>
<td align="center"><img src="docs/panneau.png" alt="Panneau de détails" width="440"><br><sub>Panneau de détails</sub></td>
<td align="center"><img src="docs/flottante.png" alt="Fenêtre flottante" width="285"><br><sub>Fenêtre flottante</sub></td>
</tr>
</table>

<p align="center"><img src="docs/barre.png" alt="Indicateur dans une barre des tâches transparente" width="558"><br><sub>Indicateur dans une barre des tâches transparente</sub></p>

<sub>Captures réelles sous Windows 11. Celle de la fenêtre flottante a été agrandie par IA pour la netteté.</sub>

## Installation

**Prérequis** : Windows 10 récent ou Windows 11 (x64). .NET Framework 4.8 est déjà inclus dans Windows.

1. Télécharge le projet (**Code → Download ZIP**, puis extrais-le) ou clone-le :
   ```powershell
   git clone https://github.com/SNX830/QuotaBar.git
   ```
2. Lance **`Installer.cmd`**. Il compile QuotaBar avec le compilateur fourni par Windows, le copie dans `%LOCALAPPDATA%\QuotaBar` et le démarre. Il propose aussi d'activer la ligne de statut de Claude Code, une source de secours facultative : tu peux répondre **N**.
3. **Codex** fonctionne tout de suite, à condition d'être connecté dans l'appli Codex.
4. **Claude Code** : fais clic droit sur l'indicateur → **Connecter Claude Code…**, puis valide la connexion dans ton navigateur. Cette étape n'est à faire qu'une fois.

Pour mettre à jour, quitte QuotaBar (clic droit → **Quitter**) puis relance `Installer.cmd`.

## Utilisation

| Action | Effet |
| --- | --- |
| Clic sur l'indicateur ou sur l'icône de notification | Ouvre ou ferme le panneau de détails. Échap ou un clic ailleurs le ferme aussi. |
| Clic droit → **Claude Code** / **ChatGPT / Codex** | Affiche ou masque un service. |
| Clic droit → **Fenêtre flottante** | Affiche ou masque la mini-fenêtre toujours visible. |
| Clic droit → **Actualisation** | Choisit l'intervalle : 30 s, 1, 2, 5 ou 10 min. |
| Clic droit → **Icône seule** | Garde seulement l'icône dans la zone de notification. |
| Clic droit → **Décaler** / **Rapprocher de l'horloge** | Ajuste la position de l'indicateur dans la barre. |
| Clic droit → **Démarrer avec Windows** | Active ou désactive le lancement à l'ouverture de session. |
| Fenêtre flottante : glisser | La déplace. Un simple clic ouvre les détails. |
| Fenêtre flottante : clic droit → **Figer la position** | La verrouille sur place. Le même menu permet de la fermer. |

<p align="center"><img src="docs/menu.png" alt="Menu du clic droit" width="271"><br><sub>Menu du clic droit</sub></p>

Sous les deux anneaux de chaque service, le panneau indique la date de la prochaine réinitialisation. À droite du nom, il affiche l'heure du dernier relevé, ou la raison d'un souci (« Hors ligne », « Session expirée », etc.).

## Confidentialité et fonctionnement

QuotaBar n'a **ni serveur, ni télémétrie, ni compte**. Il réutilise les connexions déjà présentes sur ton PC :

| Service | Jeton lu | Seule adresse contactée |
| --- | --- | --- |
| Codex | `%USERPROFILE%\.codex\auth.json` (ou `CODEX_HOME`) | `chatgpt.com` |
| Claude Code | `%USERPROFILE%\.claude\.credentials.json` (ou `CLAUDE_CONFIG_DIR`) | `api.anthropic.com`, `platform.claude.com` |

- Chaque jeton n'est envoyé **qu'au service qui l'a émis**, pour lire tes propres quotas.
- Quand le jeton Claude expire, QuotaBar le renouvelle comme le fait Claude Code et réécrit le fichier.
- L'appli de bureau Claude garde sa connexion chiffrée et ne la partage pas. C'est pour ça que l'étape **Connecter Claude Code…** est nécessaire.
- **Secours hors ligne** : si un serveur ne répond pas, QuotaBar affiche le dernier relevé local. Pour Codex, il le lit dans les journaux de session ; pour Claude Code en terminal, dans le cache de la ligne de statut. Un quota dont l'échéance est passée s'affiche à 100 %.

Seuls des pourcentages, des échéances et tes réglages sont enregistrés, dans `%LOCALAPPDATA%\QuotaBar`.

## Limites

- Les adresses de quotas utilisées sont celles des applis officielles. Elles ne sont pas documentées publiquement et peuvent changer sans préavis.
- Les limites des conversations ChatGPT classiques ne sont pas incluses : seules celles de Codex le sont.
- L'indicateur suit la barre des tâches de l'écran principal. Les barres des écrans secondaires et les barres de remplacement ne sont pas prises en charge. Sur une barre verticale étroite, seule l'icône peut apparaître.
- Avec beaucoup d'applications ouvertes, l'indicateur peut chevaucher des icônes. Dans ce cas, utilise **Décaler** ou **Icône seule**.

## Désinstallation

1. Clic droit → décoche **Démarrer avec Windows**, puis **Quitter**.
2. Si tu as activé la ligne de statut de Claude Code à l'installation, retire-la :
   ```powershell
   & "$env:LOCALAPPDATA\QuotaBar\QuotaBar.exe" --disconnect
   ```
3. Supprime le dossier `%LOCALAPPDATA%\QuotaBar`.

## Développement

Le projet est en C# (WPF et WinForms), sans dépendance externe. Il se compile avec le `csc.exe` de .NET Framework, présent sur tout Windows.

```powershell
.\build.cmd                                              # compile QuotaBar.exe
Start-Process -Wait .\QuotaBar.exe --test; Get-Content test.log
Start-Process -Wait .\QuotaBar.exe --smoke               # crée le panneau et l'icône sans rien configurer
```

| Fichier | Rôle |
| --- | --- |
| `App.cs` | Fenêtres, suivi de la barre des tâches, menus, réglages |
| `Panel.cs` | Dessin des anneaux, de la barre, du panneau et de la fenêtre flottante |
| `Usage.cs` | Lecture des quotas en direct et en secours local |
| `Setup.cs` | Ajout ou retrait de la ligne de statut de Claude Code |
| `Tests.cs` | Tests des calculs, de l'affichage et des sources |

## Licence

Distribué sous licence [MIT](LICENSE) : tu peux utiliser, modifier et redistribuer QuotaBar librement, à condition de conserver la mention de copyright.

---

<sub>QuotaBar est un projet indépendant, sans lien avec Anthropic ni OpenAI. Claude et Claude Code sont des marques d'Anthropic ; ChatGPT et Codex sont des marques d'OpenAI.</sub>
