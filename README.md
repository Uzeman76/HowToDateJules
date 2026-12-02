# ♥ HowToDateJules ♥
> *Le simulateur de séduction officiel — Édition Visual Novel Japonais Pixel Art (WPF) !*

Bienvenue dans **How To Date Jules**, un visual novel / dating sim en **Pixel Art japonais** développé en **C# / WPF (.NET 11)**. Vous y incarnez un personnage qui tente de conquérir le cœur de Jules à travers différents rendez-vous et situations interactives. Vos choix influenceront directement la jauge d'amour de Jules et détermineront l'issue (explosive !) de votre histoire !

---

## ✨ Fonctionnalités Principales

### 🌸 Interface Visual Novel Japonais en Pixel Art (WPF)
- **7 décors Pixel Art dédiés (16:9)** : Colline aux cerisiers au coucher du soleil, Parc fleuri & stand de glaces, Couloir des casiers, Salle de TP de sciences, Toit du lycée, Appartement tamisé aux bougies, et Scène d'intervention de la Police Nationale.
- **6 sprites expressifs de Jules** : Souriant, charmeur/clin d'œil, rougissant, blessé/triste, tenue de soirée intime, et paniqué menotté en caleçon à cœurs.
- **Effets visuels dynamiques** : Pluie de pétales de sakura, lueurs de bougies flottantes, tremblement d'écran (`CLAC !` / `BOOOOOOM !`), gyrophares bleu/rouge et glissement fluide de Jules lors de l'affichage des choix.
- **Mode Plein Écran (`F11`)** et mise à l'échelle nette (`NearestNeighbor`).

### 🎵 Moteur Audio 8-bit / 16-bit Synthétisé (`RetroAudioEngine`)
- **Musiques chiptune intégrées** générées en mémoire selon le lieu (Écran titre, Romance de jour, Soirée intime, Assaut de police).
- **Effets sonores rétro** : Bips vocaux lors du défilement machine à écrire façon Pokémon/Visual Novel, jingles bonus/malus d'amour (`♥` / `💔`), explosion de porte et sirène `Pin-Pon` (activables/coupables via `M` ou le bouton `🔊 SON`).

### 👤 Personnalisation du Joueur & Easter Eggs de l'Âge
- Fiche d'inscription façon carnet d'élève japonais (`生徒手帳`) : **Nom**, **Âge** et **Sexe** (*Homme*, *Femme*, *Non-binaire*) avec Jules qui réagit en direct.
- **Easter Eggs Humoristiques sur l'Âge** :
  - *Moins de 18 ans* :
    - 1ère tentative : `Je vais appeler les flics , le beau Jules ne fréquente pas les mineurs` (refusé, Jules paniqué + sirène).
    - 2ème tentative : `Oh après tout l'age n'est qu'un concept moderne établie par des gens trop peu ouvert d'esprit` (validé !).
  - *Plus de 65 ans* :
    - 1ère tentative : `Désolé mais le beau Jules ne mange pas de pomme Granny` (refusé).
    - 2ème tentative : `Bon allé pourquoi pas se laisser une petite chance, on peut se trouver un point commun` (validé !).

### 🗺️ Multi-Dates, Bilan Amoureux & Grand Coup de Théâtre
1. **Le Date au Parc** (`situation_parc.txt`) : La rencontre fortuite, le café renversé, le stand de glaces.
2. **Une Journée à l'École** (`situation_ecole.txt`) : Retrouvailles devant les casiers, TP de sciences en binôme, toit de l'école et confession sous les cerisiers.
3. **Soirée Intime chez Jules** (`situation_maison.txt`) : L'ambiance feutrée, le verre sur le canapé... jusqu'au grand coup de filet de la **Brigade de Contrôle des Enseignants** et au **Rapport d'Enquête Officiel de la Police Nationale** !
- **Tableau Récapitulatif de fin de date** : Liste des `[✓ BON CHOIX]`, `[✗ MAUVAIS CHOIX]`, `[~ NEUTRE]`, évolution nette d'amour et réaction de Jules.

### 💖 Système de Jauge d'Amour & Sauvegarde Continue (`sauvegarde.txt`)
- Jauge à **10 cœurs Pixel Art** démarrant à **20%** (*❄️ Froid & Distant*, *💭 Intrigué*, *😊 Complice*, *💖 Coup de cœur*, *💘 Fou amoureux !*).
- **Sauvegarde automatique scène par scène** dans `sauvegarde.txt` avec reprise immédiate sur l'écran titre.

---

## 🚀 Lancement Rapide

### Option 1 : Exécutable autonome Windows (`.exe`)
Double-cliquez directement sur **`Publish/HowToDateJules.exe`** (aucune installation requise).

### Option 2 : Depuis le code source (.NET SDK 11.0)
```bash
dotnet run --project ConsoleApp2
```

### ⌨️ Contrôles en jeu
- **`Clic gauche` / `Espace` / `Entrée`** : Passer l'effet machine à écrire (*Skip*) ou avancer au dialogue suivant.
- **`Clic` ou touches `1` • `2` • `3`** : Sélectionner un choix de dialogue.
- **`M`** : Activer / couper l'audio.
- **`F11`** : Basculer en Plein Écran.

---

## 📂 Structure du Projet

```text
HowToDateJules/
├── ConsoleApp2/                      # Application WPF C# (.NET 11 Windows)
│   ├── App.xaml / App.xaml.cs        # Configuration globale & styles Pixel Art
│   ├── MainWindow.xaml / .cs         # Interface Visual Novel, animations & scènes
│   ├── RetroAudioEngine.cs           # Synthétiseur audio 8-bit/16-bit en mémoire
│   ├── ScenarioManager.cs            # Moteur de parsing des scénarios .txt
│   ├── SaveManager.cs                # Lecture/écriture de sauvegarde.txt
│   ├── Player.cs / Situation.cs      # Modèles de données joueur, scènes & choix
│   ├── Assets/                       # Décors 16:9, sprites transparents de Jules & icône
│   └── situation_*.txt               # Fichiers de scénarios modifiables
├── Publish/
│   └── HowToDateJules.exe            # Exécutable autonome prêt à lancer
├── README.md
└── ConsoleApp2.slnx
```

---

*Développé avec amour (et sous couverture) pour séduire Jules ♥*
