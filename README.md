# QuotaBar

Indicateur Windows des quotas **restants** de Claude Code et de Codex, sur cinq heures et sept jours. Les anneaux orange représentent Claude et les bleus représentent Codex.

![Barre avec données de démonstration](bar.png)

![Panneau avec données de démonstration](detail.png)

## Installation

1. Sous Windows 10 récent ou 11 x64 avec .NET Framework 4.8, extraire le ZIP puis lancer **Installer.cmd**. Depuis les sources, le script compile automatiquement avec le compilateur Windows. Aucune installation de SDK ni élévation requise.
2. Choisir **O** pour connecter Claude Code, puis relancer Claude Code et envoyer une requête. Choisir **N** pour utiliser uniquement Codex et décocher Claude dans le menu.
3. Cliquer sur les anneaux ou sur l’icône dans la zone de notification pour les détails. Échap ou un clic à l’extérieur ferme le panneau. Le clic droit permet de sélectionner les services, de déplacer l’indicateur, de l’actualiser, de gérer le démarrage ou de quitter.

L’installation copie QuotaBar.exe dans %LOCALAPPDATA%\QuotaBar. Le premier lancement active le démarrage à l’ouverture de session via la valeur QuotaBar de HKCU\Software\Microsoft\Windows\CurrentVersion\Run. Pour une mise à jour, quitter l'application avant de relancer l'installateur.

## Sources et limites

- La lecture locale a lieu toutes les 15 secondes. Le panneau précise la date de chaque relevé et les prochaines réinitialisations en heure locale. Un tiret indique un quota absent ou expiré. Les valeurs sont arrondies. Une consommation depuis un autre appareil peut rester invisible jusqu’à la prochaine activité locale.
- Codex lit les événements token_count des 12 derniers journaux JSONL sous CODEX_HOME\sessions (par défaut %USERPROFILE%\.codex\sessions), jusqu’à 16 Mio par fichier. Seules les limites Codex sur 300 et 10 080 minutes sont retenues. Les limites des conversations ChatGPT classiques ne sont pas incluses. Le format local peut évoluer.
- Claude utilise [statusLine](https://code.claude.com/docs/en/statusline) et les champs rate_limits disponibles selon le forfait. L’intégration vise Claude Code en terminal. Elle sauvegarde settings.json à côté du fichier avant modification et respecte CLAUDE_CONFIG_DIR. Une ligne personnalisée existante reste intacte. Dans ce cas, transmettre une copie du JSON reçu sur stdin à la commande suivante depuis le script existant et ignorer sa sortie si nécessaire.

~~~cmd
"%LOCALAPPDATA%\QuotaBar\QuotaBar.exe" --claude
~~~

QuotaBar ne contacte aucun serveur et ne lit aucune clé d’API. Le cache Claude local contient les pourcentages, les échéances et l’heure du relevé. Décocher Claude masque son affichage. Pour arrêter la collecte, utiliser --disconnect.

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
