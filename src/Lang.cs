using System;
using System.Collections.Generic;
using System.IO;

namespace CicUsbSuite
{
    /// <summary>The languages of the car plugins. The English text is the key of the others.</summary>
    internal static class Lang
    {
        public static readonly string[] Codes = { "en", "es", "de", "fr", "it" };
        public static readonly string[] Names = { "English", "Español", "Deutsch", "Français", "Italiano" };

        private static readonly string Setting = Path.Combine(Program.Folder, "language.txt");

        public static int Index { get; private set; }

        /// <summary>False until the user has chosen a language on the first start.</summary>
        public static bool Chosen { get; private set; }

        public static void Load()
        {
            try
            {
                var i = File.Exists(Setting) ? Array.IndexOf(Codes, File.ReadAllText(Setting).Trim()) : -1;
                Chosen = i >= 0;
                Index = Math.Max(i, 0);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Show(int index) => Index = index;

        public static void Save()
        {
            Chosen = true;
            try
            {
                Directory.CreateDirectory(Program.Folder);
                File.WriteAllText(Setting, Codes[Index]);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string T(string english) => Index > 0 && Table.TryGetValue(english, out var t) ? t[Index - 1] : english;

        public static string T(string english, params object[] values) => string.Format(T(english), values);

        // es, de, fr, it
        internal static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            ["Language"] = new[] { "Idioma", "Sprache", "Langue", "Lingua" },
            ["Continue"] = new[] { "Continuar", "Weiter", "Continuer", "Continua" },
            ["You can change it later in About."] = new[] { "Puedes cambiarlo después en Acerca de.", "Du kannst sie später unter Info ändern.", "Vous pourrez la changer plus tard dans À propos.", "Puoi cambiarla in seguito in Info." },
            ["The app is already open."] = new[] { "La aplicación ya está abierta.", "Die App ist bereits geöffnet.", "L'application est déjà ouverte.", "L'app è già aperta." },
            ["Minimize"] = new[] { "Minimizar", "Minimieren", "Réduire", "Riduci" },
            ["Close"] = new[] { "Cerrar", "Schließen", "Fermer", "Chiudi" },

            ["Install"] = new[] { "Instalar", "Installieren", "Installer", "Installa" },
            ["Uninstall"] = new[] { "Desinstalar", "Deinstallieren", "Désinstaller", "Disinstalla" },
            ["About"] = new[] { "Acerca de", "Info", "À propos", "Info" },

            ["Make a stick"] = new[] { "Crear un USB", "Stick erstellen", "Créer une clé", "Crea una chiavetta" },
            ["Make an uninstall stick"] = new[] { "Crear un USB de desinstalación", "Deinstallations-Stick erstellen", "Créer une clé de désinstallation", "Crea una chiavetta di disinstallazione" },
            ["Project"] = new[] { "Proyecto", "Projekt", "Projet", "Progetto" },
            ["Remove"] = new[] { "Quitar", "Entfernen", "Supprimer", "Rimuovi" },
            ["CFW and plugins"] = new[] { "CFW y plugins", "CFW und Plugins", "CFW et plugins", "CFW e plugin" },
            ["Not available yet"] = new[] { "Aún no disponible", "Noch nicht verfügbar", "Pas encore disponible", "Non ancora disponibile" },
            ["Apps"] = new[] { "Aplicaciones", "Apps", "Applications", "App" },
            ["only for cars with xDrive"] = new[] { "solo para coches con xDrive", "nur für Autos mit xDrive", "seulement pour les voitures xDrive", "solo per auto con xDrive" },
            ["Uninstaller"] = new[] { "Desinstalador", "Deinstallation", "Désinstallation", "Disinstallazione" },
            ["Also delete apps, settings, data and logs"] = new[] { "Borrar también apps, ajustes, datos y registros", "Auch Apps, Einstellungen, Daten und Logs löschen", "Supprimer aussi applis, réglages, données et journaux", "Elimina anche app, impostazioni, dati e log" },
            ["When this is off, they stay in the car and come back if you install CFW again."] = new[] { "Si está desactivado, se quedan en el coche y vuelven al instalar CFW de nuevo.", "Wenn aus, bleiben sie im Auto und sind nach einer neuen Installation wieder da.", "Si désactivé, ils restent dans la voiture et reviennent en réinstallant CFW.", "Se disattivato, restano nell'auto e tornano reinstallando CFW." },
            ["USB stick"] = new[] { "Memoria USB", "USB-Stick", "Clé USB", "Chiavetta USB" },
            ["Your other files stay on it"] = new[] { "Tus otros archivos se conservan", "Deine anderen Dateien bleiben erhalten", "Vos autres fichiers sont conservés", "Gli altri tuoi file restano" },
            ["Refresh"] = new[] { "Actualizar", "Aktualisieren", "Actualiser", "Aggiorna" },
            ["No USB stick found"] = new[] { "No se encuentra ningún USB", "Kein USB-Stick gefunden", "Aucune clé USB trouvée", "Nessuna chiavetta trovata" },
            ["The car needs FAT32. Erase everything on {0} and format it."] = new[] { "El coche necesita FAT32. Borrar todo en {0} y formatear.", "Das Auto braucht FAT32. Alles auf {0} löschen und formatieren.", "La voiture exige FAT32. Tout effacer sur {0} et formater.", "L'auto richiede FAT32. Cancella tutto su {0} e formatta." },
            ["Make stick"] = new[] { "Crear USB", "Stick erstellen", "Créer la clé", "Crea chiavetta" },
            ["Make uninstall stick"] = new[] { "Crear USB de desinstalación", "Deinstallations-Stick erstellen", "Créer la clé de désinstallation", "Crea chiavetta di disinstallazione" },
            ["Erase and make stick"] = new[] { "Borrar y crear USB", "Löschen und Stick erstellen", "Effacer et créer la clé", "Cancella e crea chiavetta" },
            ["Ready"] = new[] { "Listo", "Bereit", "Prêt", "Pronto" },
            ["Insert a USB stick"] = new[] { "Inserta un USB", "USB-Stick einstecken", "Insérez une clé USB", "Inserisci una chiavetta" },
            ["Wrong format"] = new[] { "Formato incorrecto", "Falsches Format", "Mauvais format", "Formato errato" },
            ["Getting the versions..."] = new[] { "Buscando versiones...", "Versionen werden geladen...", "Recherche des versions...", "Ricerca versioni..." },
            ["No internet, using the saved copies"] = new[] { "Sin internet, se usan las copias guardadas", "Kein Internet, gespeicherte Kopien", "Pas d'internet, copies enregistrées", "Niente internet, uso le copie salvate" },
            ["No internet"] = new[] { "Sin internet", "Kein Internet", "Pas d'internet", "Niente internet" },

            ["Making the stick"] = new[] { "Creando el USB", "Stick wird erstellt", "Création de la clé", "Creazione della chiavetta" },
            ["Making the uninstall stick"] = new[] { "Creando el USB de desinstalación", "Deinstallations-Stick wird erstellt", "Création de la clé de désinstallation", "Creazione della chiavetta di disinstallazione" },
            ["Working..."] = new[] { "Trabajando...", "In Arbeit...", "En cours...", "In corso..." },
            ["Downloading {0}"] = new[] { "Descargando {0}", "{0} wird geladen", "Téléchargement de {0}", "Scarico {0}" },
            ["Checking the downloads"] = new[] { "Comprobando las descargas", "Downloads werden geprüft", "Vérification des téléchargements", "Controllo dei download" },
            ["Erasing the stick"] = new[] { "Borrando el USB", "Stick wird gelöscht", "Effacement de la clé", "Cancellazione della chiavetta" },
            ["Copying {0}"] = new[] { "Copiando {0}", "{0} wird kopiert", "Copie de {0}", "Copio {0}" },
            ["Comparing with the originals"] = new[] { "Comparando con los originales", "Vergleich mit den Originalen", "Comparaison avec les originaux", "Confronto con gli originali" },
            ["Leave the stick in until this is finished."] = new[] { "No saques el USB hasta que termine.", "Stick bis zum Ende eingesteckt lassen.", "Laissez la clé branchée jusqu'à la fin.", "Lascia la chiavetta inserita fino alla fine." },
            ["Download the latest versions"] = new[] { "Descargar las últimas versiones", "Neueste Versionen laden", "Télécharger les dernières versions", "Scarica le ultime versioni" },
            ["Check the downloads"] = new[] { "Comprobar las descargas", "Downloads prüfen", "Vérifier les téléchargements", "Controlla i download" },
            ["Copy to the stick"] = new[] { "Copiar al USB", "Auf den Stick kopieren", "Copier sur la clé", "Copia sulla chiavetta" },
            ["Read back and compare"] = new[] { "Leer y comparar", "Zurücklesen und vergleichen", "Relire et comparer", "Rileggi e confronta" },
            ["Done"] = new[] { "Hecho", "Fertig", "Terminé", "Fatto" },
            ["Working"] = new[] { "En curso", "Läuft", "En cours", "In corso" },

            ["Stick ready"] = new[] { "USB listo", "Stick fertig", "Clé prête", "Chiavetta pronta" },
            ["Uninstall stick ready"] = new[] { "USB de desinstalación listo", "Deinstallations-Stick fertig", "Clé de désinstallation prête", "Chiavetta di disinstallazione pronta" },
            ["You can take it out"] = new[] { "Ya puedes sacarlo", "Du kannst ihn abziehen", "Vous pouvez la retirer", "Puoi estrarla" },
            ["On the stick"] = new[] { "En el USB", "Auf dem Stick", "Sur la clé", "Sulla chiavetta" },
            ["It removes"] = new[] { "Quita", "Entfernt wird", "Elle supprime", "Rimuove" },
            ["Checked"] = new[] { "Comprobado", "Geprüft", "Vérifié", "Controllato" },
            ["{0} and {1}"] = new[] { "{0} y {1}", "{0} und {1}", "{0} et {1}", "{0} e {1}" },
            ["CFW, the apps, their data and logs"] = new[] { "CFW, las apps, sus datos y registros", "CFW, die Apps, ihre Daten und Logs", "CFW, les applis, leurs données et journaux", "CFW, le app, i loro dati e i log" },
            ["CFW only, the apps and data stay"] = new[] { "Solo CFW, las apps y los datos se quedan", "Nur CFW, Apps und Daten bleiben", "CFW seul, applis et données restent", "Solo CFW, app e dati restano" },
            ["In the car"] = new[] { "En el coche", "Im Auto", "Dans la voiture", "In auto" },
            ["Turn on the ignition and wait until iDrive has fully started (2-3 minutes at most)."] = new[] { "Pon el contacto y espera a que iDrive arranque del todo (2-3 minutos como máximo).", "Zündung einschalten und warten, bis iDrive ganz gestartet ist (höchstens 2-3 Minuten).", "Mettez le contact et attendez que l'iDrive ait fini de démarrer (2-3 minutes maximum).", "Accendi il quadro e aspetta che iDrive sia avviato del tutto (2-3 minuti al massimo)." },
            ["Insert the stick. A progress screen appears."] = new[] { "Inserta el USB. Aparece una pantalla de progreso.", "Stick einstecken. Eine Fortschrittsanzeige erscheint.", "Insérez la clé. Un écran de progression s'affiche.", "Inserisci la chiavetta. Appare una schermata di avanzamento." },
            ["Leave it in until the screen restarts by itself. If everything was up to date, it does not restart."] = new[] { "Déjalo puesto hasta que la pantalla se reinicie sola. Si todo estaba al día, no se reinicia.", "Eingesteckt lassen, bis der Bildschirm von selbst neu startet. War alles aktuell, startet er nicht neu.", "Laissez-la jusqu'au redémarrage automatique de l'écran. Si tout était à jour, il ne redémarre pas.", "Lasciala inserita finché lo schermo si riavvia da solo. Se era tutto aggiornato, non si riavvia." },
            ["Open Settings > CFW to see your apps."] = new[] { "Abre Ajustes > CFW para ver tus apps.", "Unter Einstellungen > CFW siehst du deine Apps.", "Ouvrez Réglages > CFW pour voir vos applis.", "Apri Impostazioni > CFW per vedere le tue app." },
            ["Insert the stick. It first saves the logs to the stick, then removes CFW."] = new[] { "Inserta el USB. Primero guarda los registros en el USB y después quita CFW.", "Stick einstecken. Er sichert zuerst die Logs auf den Stick und entfernt dann CFW.", "Insérez la clé. Elle enregistre d'abord les journaux, puis supprime CFW.", "Inserisci la chiavetta. Prima salva i log sulla chiavetta, poi rimuove CFW." },
            ["Leave it in until the screen restarts by itself."] = new[] { "Déjalo puesto hasta que la pantalla se reinicie sola.", "Eingesteckt lassen, bis der Bildschirm von selbst neu startet.", "Laissez-la jusqu'au redémarrage automatique de l'écran.", "Lasciala inserita finché lo schermo si riavvia da solo." },
            ["Good to know"] = new[] { "Conviene saber", "Gut zu wissen", "Bon à savoir", "Buono a sapersi" },
            ["No CFW menu? The car needs REMOTE_HMI coded to active. This stick cannot change coding."] = new[] { "¿No aparece CFW? El coche necesita REMOTE_HMI codificado como activo. Este USB no cambia la codificación.", "Kein CFW-Menü? Im Auto muss REMOTE_HMI auf aktiv codiert sein. Der Stick ändert keine Codierung.", "Pas de menu CFW ? REMOTE_HMI doit être codé sur actif. Cette clé ne change pas le codage.", "Nessun menu CFW? Nell'auto REMOTE_HMI deve essere codificato attivo. La chiavetta non cambia la codifica." },
            ["xDrive 0.9 already in the car? Its number is higher, so install this one from Settings > CFW."] = new[] { "¿Ya tienes xDrive 0.9? Su número es mayor: instala este desde Ajustes > CFW.", "Schon xDrive 0.9 im Auto? Die Nummer ist höher: diese Version unter Einstellungen > CFW installieren.", "Déjà xDrive 0.9 ? Son numéro est plus élevé : installez celui-ci dans Réglages > CFW.", "Hai già xDrive 0.9? Il suo numero è più alto: installa questo da Impostazioni > CFW." },
            ["Keep this stick apart from the install stick, so that you do not remove CFW by mistake."] = new[] { "Guarda este USB aparte del de instalación, para no quitar CFW por error.", "Bewahre diesen Stick getrennt vom Installations-Stick auf, damit du CFW nicht aus Versehen entfernst.", "Rangez cette clé à part de la clé d'installation, pour ne pas supprimer CFW par erreur.", "Tieni questa chiavetta separata da quella di installazione, per non rimuovere CFW per errore." },
            ["Make another"] = new[] { "Crear otro", "Noch einen erstellen", "En créer une autre", "Creane un'altra" },

            ["Stick not finished"] = new[] { "USB sin terminar", "Stick nicht fertig", "Clé non terminée", "Chiavetta non completata" },
            ["What happened"] = new[] { "Qué ha pasado", "Was passiert ist", "Ce qui s'est passé", "Cosa è successo" },
            ["Do not use this stick in the car until it is finished."] = new[] { "No uses este USB en el coche hasta que esté terminado.", "Den Stick erst im Auto verwenden, wenn er fertig ist.", "N'utilisez pas cette clé dans la voiture avant qu'elle soit terminée.", "Non usare questa chiavetta in auto finché non è completata." },
            ["Try again"] = new[] { "Reintentar", "Erneut versuchen", "Réessayer", "Riprova" },

            ["Updates"] = new[] { "Actualizaciones", "Updates", "Mises à jour", "Aggiornamenti" },
            ["Version"] = new[] { "Versión", "Version", "Version", "Versione" },
            ["Check for updates"] = new[] { "Buscar actualizaciones", "Nach Updates suchen", "Rechercher", "Cerca aggiornamenti" },
            ["Checking..."] = new[] { "Buscando...", "Suche läuft...", "Recherche...", "Ricerca..." },
            ["Up to date"] = new[] { "Al día", "Aktuell", "À jour", "Aggiornata" },
            ["Update available"] = new[] { "Actualización disponible", "Update verfügbar", "Mise à jour disponible", "Aggiornamento disponibile" },
            ["Restart to finish the update"] = new[] { "Reinicia para terminar", "Neu starten, um das Update abzuschließen", "Redémarrez pour terminer", "Riavvia per completare" },
            ["Restart now"] = new[] { "Reiniciar ahora", "Jetzt neu starten", "Redémarrer", "Riavvia ora" },
            ["Update failed"] = new[] { "Error al actualizar", "Update fehlgeschlagen", "Échec de la mise à jour", "Aggiornamento non riuscito" },
            ["Credits"] = new[] { "Créditos", "Mitwirkende", "Crédits", "Riconoscimenti" },
            ["original projects"] = new[] { "proyectos originales", "Originalprojekte", "projets d'origine", "progetti originali" },
            ["these versions and this app"] = new[] { "estas versiones y esta app", "diese Versionen und diese App", "ces versions et cette appli", "queste versioni e questa app" },
            ["by Anthropic"] = new[] { "de Anthropic", "von Anthropic", "d'Anthropic", "di Anthropic" },
            ["Code, design and translations"] = new[] { "Código, diseño y traducciones", "Code, Design und Übersetzungen", "Code, design et traductions", "Codice, design e traduzioni" },
            ["Reviews of the original CFW"] = new[] { "Revisiones del CFW original", "Prüfung des originalen CFW", "Relectures du CFW d'origine", "Revisioni del CFW originale" },
            ["Graphics library and font"] = new[] { "Biblioteca gráfica y fuente", "Grafikbibliothek und Schrift", "Bibliothèque graphique et police", "Libreria grafica e font" },
            ["Free for noncommercial use under the {0}. Plugins: Copyright (c) 2026 josemalm32. Not made or approved by BMW. BMW is a trademark of BMW AG."] = new[] {
                "Gratis para uso no comercial bajo la {0}. Plugins: Copyright (c) 2026 josemalm32. No es de BMW ni está aprobado por BMW. BMW es una marca de BMW AG.",
                "Kostenlos für nichtkommerzielle Nutzung unter der {0}. Plugins: Copyright (c) 2026 josemalm32. Nicht von BMW erstellt oder freigegeben. BMW ist eine Marke der BMW AG.",
                "Gratuit pour un usage non commercial sous {0}. Plugins : Copyright (c) 2026 josemalm32. Ni créé ni approuvé par BMW. BMW est une marque de BMW AG.",
                "Gratis per uso non commerciale con la {0}. Plugin: Copyright (c) 2026 josemalm32. Non creato né approvato da BMW. BMW è un marchio di BMW AG." },

            ["There is no release on GitHub yet."] = new[] { "Aún no hay ninguna versión en GitHub.", "Es gibt noch keine Version auf GitHub.", "Il n'y a pas encore de version sur GitHub.", "Non c'è ancora una versione su GitHub." },
            ["GitHub cannot be reached. Check the internet connection and try again."] = new[] { "No se puede acceder a GitHub. Comprueba la conexión a internet y reinténtalo.", "GitHub ist nicht erreichbar. Prüfe die Internetverbindung und versuche es erneut.", "GitHub est injoignable. Vérifiez la connexion internet et réessayez.", "GitHub non è raggiungibile. Controlla la connessione internet e riprova." },
            ["The download stopped. Check the internet connection and try again."] = new[] { "La descarga se ha cortado. Comprueba la conexión a internet y reinténtalo.", "Der Download wurde unterbrochen. Prüfe die Internetverbindung und versuche es erneut.", "Le téléchargement s'est arrêté. Vérifiez la connexion internet et réessayez.", "Il download si è interrotto. Controlla la connessione internet e riprova." },
            ["The download is damaged. Try again."] = new[] { "La descarga está dañada. Reinténtalo.", "Der Download ist beschädigt. Versuche es erneut.", "Le téléchargement est endommagé. Réessayez.", "Il download è danneggiato. Riprova." },
            ["The release on GitHub is not complete."] = new[] { "La versión de GitHub no está completa.", "Die Version auf GitHub ist nicht vollständig.", "La version sur GitHub n'est pas complète.", "La versione su GitHub non è completa." },
            ["There is not enough space on the stick."] = new[] { "No hay espacio suficiente en el USB.", "Auf dem Stick ist nicht genug Platz.", "Il n'y a pas assez de place sur la clé.", "Non c'è abbastanza spazio sulla chiavetta." },
            ["The stick cannot be written. Is it still inserted, or write protected?"] = new[] { "No se puede escribir en el USB. ¿Sigue puesto, o está protegido?", "Der Stick lässt sich nicht beschreiben. Steckt er noch, oder ist er schreibgeschützt?", "Impossible d'écrire sur la clé. Est-elle toujours branchée, ou protégée ?", "Impossibile scrivere sulla chiavetta. È ancora inserita, o è protetta?" },
            ["The stick did not keep the files correctly. Try another stick."] = new[] { "El USB no ha guardado bien los archivos. Prueba con otro.", "Der Stick hat die Dateien nicht richtig gespeichert. Nimm einen anderen.", "La clé n'a pas bien conservé les fichiers. Essayez-en une autre.", "La chiavetta non ha salvato bene i file. Provane un'altra." },
            ["The stick was changed. Choose it again."] = new[] { "El USB ha cambiado. Elígelo de nuevo.", "Der Stick wurde gewechselt. Wähle ihn erneut.", "La clé a changé. Choisissez-la de nouveau.", "La chiavetta è cambiata. Sceglila di nuovo." },
            ["Windows needs your permission to erase the stick."] = new[] { "Windows necesita tu permiso para borrar el USB.", "Windows braucht deine Erlaubnis, um den Stick zu löschen.", "Windows a besoin de votre autorisation pour effacer la clé.", "Windows ha bisogno del tuo permesso per cancellare la chiavetta." },
            ["Windows could not format the stick as FAT32. Use a stick of 32 GB or less."] = new[] { "Windows no ha podido formatear el USB en FAT32. Usa uno de 32 GB o menos.", "Windows konnte den Stick nicht als FAT32 formatieren. Nimm einen mit höchstens 32 GB.", "Windows n'a pas pu formater la clé en FAT32. Utilisez une clé de 32 Go ou moins.", "Windows non è riuscito a formattare la chiavetta in FAT32. Usane una da 32 GB o meno." },
            ["The app cannot replace itself in this folder. Move it to another folder, such as Downloads, and try again."] = new[] { "La aplicación no puede sustituirse en esta carpeta. Muévela a otra, como Descargas, y reinténtalo.", "Die App kann sich in diesem Ordner nicht ersetzen. Verschiebe sie, zum Beispiel nach Downloads, und versuche es erneut.", "L'application ne peut pas se remplacer dans ce dossier. Déplacez-la, par exemple dans Téléchargements, et réessayez.", "L'app non può sostituirsi in questa cartella. Spostala in un'altra, come Download, e riprova." },
            ["Something unexpected went wrong."] = new[] { "Ha ocurrido algo inesperado.", "Etwas Unerwartetes ist schiefgelaufen.", "Une erreur inattendue s'est produite.", "Si è verificato un errore imprevisto." },
        };
    }
}
