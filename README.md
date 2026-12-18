# QuotaBar

Indicateur Windows des quotas **restants** de Claude Code et de Codex, sur cinq heures et sept jours. Les anneaux orange représentent Claude et les bleus représentent Codex.

![Barre avec données de démonstration](bar.png)

![Panneau avec données de démonstration](detail.png)

## Installation

1. Sous Windows 10 récent ou 11 x64 avec .NET Framework 4.8, extraire le ZIP puis lancer **Installer.cmd**. Depuis les sources, le script compile automatiquement avec le compilateur Windows. Aucune installation de SDK ni élévation requise.
2. Choisir **O** pour connecter Claude Code, puis relancer Claude Code et envoyer une requête. Choisir **N** pour utiliser uniquement Codex et décocher Claude dans le menu.
3. L’indicateur n’a ni fond ni contour : il prend l’apparence de la barre des tâches, transparente ou non. Cliquer sur les anneaux ou sur l’icône dans la zone de notification ouvre les détails dans un panneau en verre acrylique, comme les menus de Windows 11. Échap ou un clic à l’extérieur ferme le panneau. Le clic droit permet de sélectionner les services, de déplacer l’indicateur, de l’actualiser, de gérer le démarrage ou de quitter.

4. Pour garder un œil sur les quotas pendant une session de travail, cocher **Fenêtre flottante** dans le clic droit. Cette petite fenêtre en verre reste au premier plan sans prendre le focus. Elle se déplace en la glissant, et un clic l’ouvre en détail. Son clic droit permet de **figer la position** (elle ne bouge plus, et un clic ouvre les détails) ou de la fermer. Elle reste affichée et à sa place après un redémarrage, jusqu’à ce qu’on la ferme.

L’installation copie QuotaBar.exe dans %LOCALAPPDATA%\QuotaBar. Le premier lancement active le démarrage à l’ouverture de session via la valeur QuotaBar de HKCU\Software\Microsoft\Windows\CurrentVersion\Run. Pour une mise à jour, quitter l'application avant de relancer l'installateur.

## Sources et limites

- **En direct (par défaut)** : toutes les 60 secondes (réglable de 30 secondes à 10 minutes via **Actualisation** dans le clic droit), QuotaBar interroge les mêmes adresses que les applis officielles, avec les jetons de connexion déjà présents sur le PC. Le jeton Codex (CODEX_HOME\auth.json) n'est envoyé qu'à chatgpt.com, celui de Claude Code (CLAUDE_CONFIG_DIR\.credentials.json) qu'à anthropic.com / claude.com. Les valeurs incluent donc la consommation faite depuis un autre appareil. Ces adresses ne sont pas documentées publiquement et peuvent changer.
- **Claude** : l'appli de bureau garde sa connexion chiffrée et n'exécute pas la ligne de statut. Il faut donc connecter Claude Code une fois en terminal via le menu **Connecter Claude Code…** (équivalent de `claude auth login`). QuotaBar renouvelle ensuite le jeton lui-même quand il expire.
- **Secours local** : si le serveur est injoignable, QuotaBar affiche le dernier relevé local (journaux JSONL de Codex sous CODEX_HOME\sessions, ou cache de la ligne de statut Claude Code en terminal) et l'indique à la place de l'heure. Un quota dont l'échéance est passée est affiché à 100 %.

QuotaBar ne contacte aucun autre serveur et ne lit aucune clé d'API. Pour la ligne de statut Claude en terminal (facultative) :

~~~cmd
"%LOCALAPPDATA%\QuotaBar\QuotaBar.exe" --claude
~~~

Pour arrêter cette collecte, utiliser --disconnect.

La petite fenêtre suit la géométrie de la barre principale de l’Explorateur Windows, y compris lorsqu’elle sort de l’écran. Elle ne réserve pas d’espace. Un chevauchement reste possible avec beaucoup d’applications ouvertes. Les réglages de décalage et le mode « Icône seule » sont accessibles dans le menu. Sur une barre verticale étroite, seule l’icône peut apparaître. Les barres de remplacement et celles des écrans secondaires ne sont pas prises en charge.

## Développement

Lancer build.cmd pour reconstruire puis exécuter dans une invite de commandes du projet :

~~~cmd
start /wait "" QuotaBar.exe --test
type test.log
start /wait "" QuotaBar.exe --smoke
~~~

Le premier test vérifie les calculs, les positions visible et masquée, génère les deux aperçus fictifs, puis cherche un relevé local Codex sans en enregistrer les valeurs. Le second teste la création du panneau et de l’icône sans configurer le démarrage.

## Retrait

Décocher le démarrage avec Windows puis quitter QuotaBar. Dans une invite de commandes, exécuter la commande ci-dessous avant de supprimer le dossier %LOCALAPPDATA%\QuotaBar. Le retrait de la ligne gérée réécrit le JSON après sauvegarde. Si la ligne a été intégrée manuellement, la retirer du script personnalisé.

~~~cmd
"%LOCALAPPDATA%\QuotaBar\QuotaBar.exe" --disconnect
~~~
