# Smart Priorities

![Workshop preview](package/preview.png)

[Install from Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3770104072)

Mod locale per Oxygen Not Included che aggiorna automaticamente le priorità
personali dei duplicanti in base al loro livello relativo per ogni categoria di
lavoro.

Per ciascuna categoria:

- chi ha il livello più alto riceve priorità molto alta;
- gli altri vengono distribuiti proporzionalmente tra alta, normale e bassa;
- i pari livello ricevono la stessa priorità;
- nessun duplicante idoneo scende sotto priorità bassa, quindi ogni categoria
  rimane sempre coperta anche all'inizio della colonia;
- i divieti imposti dai tratti del duplicante vengono rispettati.

Le categorie senza una competenza associata usano priorità fisse: `Supporto
vitale` è alta (4) per tutti e `Attivazione` è molto alta (5), così i compiti
essenziali e gli ordini manuali non restano in attesa.

La mod gestisce duplicanti organici e bionici. Le priorità vengono ricalcolate
ogni 60 secondi di gioco da un solo controller per colonia e applicate
gradualmente, evitando che tutte le rivalutazioni dei lavori ricadano sullo
stesso frame. Un target cambiato deve inoltre restare stabile per due
rilevazioni prima di essere applicato, così i modificatori temporanei non fanno
oscillare continuamente le priorità. I duplicanti morti o in fase di
distruzione vengono esclusi sia dal calcolo sia dalla colonna Smart. Le
modifiche manuali nella schermata Priorità vengono riallineate al calcolo
automatico al ribilanciamento successivo.

Nella schermata Priorità compare una colonna `Smart` con un interruttore per
ogni duplicante; l'interruttore nell'intestazione agisce su tutta la colonia.
Lo stesso controllo compare anche nel pannello laterale quando si seleziona un
duplicante direttamente. Il controllo automatico è attivo per tutti per
impostazione predefinita, ma può essere disattivato e riattivato
individualmente. La scelta viene salvata nella partita; quando è disattivato,
la mod lascia intatte le priorità personali di quel duplicante.

## Apprendimento automatico delle skill

Dalle opzioni della mod si può attivare `Auto-learn skills toward interests`.
Quando è attiva, Smart Priorities cerca per ogni duplicante la skill con cuore
raggiungibile tramite il percorso più corto. Se servono prerequisiti senza
cuore, conserva i punti finché può apprendere l'intero percorso in una volta
sola, senza lasciare il duplicante a metà.

Prima di spendere i punti, la mod simula il morale e l'aspettativa risultanti:
procede soltanto se il percorso completo non crea un deficit di morale. A
parità di lunghezza preferisce il ramo legato al lavoro in cui il duplicante è
più competente. La funzione supporta duplicanti organici e bionici, è
disattivata per impostazione predefinita e può essere cambiata a partita
avviata senza riavviare ONI.

## Consigli dal Printing Pod

Quando si apre un Printing Pod, Smart Priorities conta i duplicanti vivi
presenti su ciascun asteroide e le relative attitudini e skill già apprese. Su
ogni candidato colora in verde il nome dell'interesse e il relativo valore
della skill quando quella competenza è tra le meno coperte sull'asteroide del
portale cliccato. Li colora invece in giallo quando la stessa competenza è
ancora più rara su un altro asteroide abitato ma non è tra le competenze meno
coperte del portale aperto. Il verde del portale cliccato ha quindi sempre la
precedenza. Le competenze già ben coperte restano nel colore normale, mentre
una stella contrassegna la scelta migliore per il portale aperto.

La valutazione evita quindi di consigliare un altro duplicante per un mestiere
già molto rappresentato e viene ricalcolata anche quando si rilanciano i
candidati.

## Aggiornamenti Workshop affidabili

La mod controlla direttamente il pacchetto pubblicato su Steam quando si apre
il menu principale. Se la cache legacy di ONI è rimasta indietro, scarica il
pacchetto corretto in background e ne pianifica l'installazione al riavvio,
senza modificare le altre mod e conservando `config.json`.

## Build

```sh
dotnet build -c Release
dotnet test -c Release
./install-local.sh
```

La build usa gli assembly della copia Steam locale di ONI. Per un percorso
diverso si può passare a MSBuild la proprietà `OniManagedDir`.
