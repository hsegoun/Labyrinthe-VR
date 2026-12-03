\# Rapport : tester le Labyrinthe d'Écho sur Meta Quest 3



\## Résumé



Le jeu tourne sur le Meta Quest 3. On l'installe en APK avec un câble USB-C, directement depuis Unity (Build And Run). On n'utilise pas Quest Link : il ne fonctionne pas sur notre PC. Les sons ne jouent pas encore, parce qu'aucun fichier son n'est assigné.



\## À faire une seule fois



\- Activer le \*\*mode développeur\*\* du casque dans l'app Meta Horizon (téléphone), puis redémarrer le casque.

\- Installer le module \*\*Android Build Support\*\* dans Unity Hub (avec OpenJDK, SDK et NDK).

\- Si Windows ne reconnaît pas le casque : installer les \*\*Oculus ADB Drivers\*\*.

\- Utiliser un câble USB-C qui transfère les données, branché directement sur le PC.



\## Réglages Unity en place



\- Plateforme \*\*Android\*\* active dans Build Profiles.

\- \*\*OpenXR\*\* activé dans XR Plug-in Management, avec seulement le groupe \*\*Meta Quest\*\* (Android XR décoché).

\- Profils de manettes Meta Quest Touch Plus / Oculus Touch ajoutés dans OpenXR.

\- Player Settings : \*\*IL2CPP\*\*, \*\*ARM64\*\*, Android 10 minimum.

\- XR Interaction Simulator réglé sur \*Instantiate In Editor Only\* : il n'apparaît pas dans le build.



\## Faire un build



1\. Dans la scène, un seul XR Origin actif. Le joueur PC de test reste désactivé.

2\. Brancher le casque et accepter « Autoriser le débogage USB » dans le casque.

3\. Ouvrir File → Build Profiles, puis Run Device → Refresh → choisir le Quest 3.

4\. Cliquer sur \*\*Build And Run\*\*. Le jeu s'installe et se lance tout seul.

5\. Dans le casque, relancer le jeu depuis Bibliothèque d'apps → Sources inconnues. Pour quitter, appuyer sur le bouton Meta → Quitter.



\## Tester sans casque



Le \*\*XR Interaction Simulator\*\* permet de jouer dans l'éditeur Unity au clavier et à la souris. WASD sert à se déplacer, et les touches `\[` et `]` à choisir la manette. Ça va plus vite qu'un build pour vérifier la logique des portes et des objets.



\## Problèmes rencontrés



\- \*\*Casque non détecté dans Run Device\*\* : il faut le mode développeur, l'autorisation du débogage USB dans le casque, un bon câble et le pilote ADB.

\- \*\*Alerte « Active Input Handling = Both »\*\* : on l'a ignorée pour l'instant. Plus tard, passer au nouvel Input System, après avoir converti les scripts qui utilisent l'ancien.

\- \*\*Pas de son\*\* : le champ Generator des Audio Sources était sur None, donc aucun son n'était assigné.



\## Audio (prochaine étape)



Deux scripts sont prêts. Ils n'ont pas encore été testés dans le projet.



\- \*\*AutoSoundAssigner\*\* : assigne automatiquement un son à toutes les portes et à tous les mécanismes selon leur nom. Pas besoin de le faire objet par objet, et ça survit aux regénérations de `\[Labyrinth\_Root]`.

\- \*\*HorrorAmbience\*\* : joue un fond sonore en boucle, plus des cris de monstres aléatoires en 3D autour du joueur.



Les deux scripts se mettent sur un objet `Audio` placé en dehors de `\[Labyrinth\_Root]`.



\## Reste à faire



\- Trouver les sons (freesound.org, Pixabay) et noter leurs licences pour les crédits.

\- Brancher les deux scripts audio et tester dans le casque.

\- Régler le Active Input Handling.

\- Mesurer les performances sur le Quest (lumières, objets animés).

