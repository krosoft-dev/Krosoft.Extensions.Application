# Outbox transactionnelle

`Krosoft.Extensions.Application.Outbox` stocke en base les messages à envoyer vers une API (erreurs, statuts, documents) puis les envoie en tâche de fond, avec nouvelles tentatives. Un consumer peut ainsi acquitter son message sans perdre l'information quand l'API cible est indisponible.

Livraison **au moins une fois** : un handler peut recevoir deux fois le même message (bail expiré, arrêt brutal). Il doit être idempotent sur `OutboxMessageContext.Id`.

## Mise en place

Modèle : la table `outbox_messages` est ajoutée au `DbContext` de l'application (la migration reste à générer côté application).

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);
    modelBuilder.ApplyOutboxConfiguration(ModelBuilderExtensions.PostgreSqlPayloadColumnType); // payload en jsonb
}
```

Services :

```csharp
services.AddDbContextPostgreSql<ConnecteurContext>(configuration);
services.AddOutbox<ConnecteurContext>(options =>
        {
            options.PollingInterval = TimeSpan.FromSeconds(10);
            options.MaxAttempts = 20;
        })
        .AddOutboxHandler<ErreurMessage, ErreurHandler>("connecteur.erreur");
```

La clé (`"connecteur.erreur"`) est stockée dans la colonne `type`. Par défaut c'est le nom du type C# : la fixer explicitement pour pouvoir renommer la classe sans casser les messages en attente.

## Écriture

```csharp
// Avec la transaction métier : la ligne est ajoutée au TContext du scope (celui de IUnitOfWork) et commitée par son SaveChanges.
outboxWriter.Enqueue(new StatutMessage(factureId, "Envoyée"));
await unitOfWork.SaveChangesAsync(cancellationToken);

// Dans un catch de consumer : scope et DbContext dédiés, sauvegarde immédiate.
catch (Exception ex)
{
    await outboxWriter.EnqueueIsolatedAsync(new ErreurMessage(factureId, ex.Message), cancellationToken);
}
```

## Ordonnancement par clé

Sans clé, aucun ordre n'est garanti : un message en attente de nouvelle tentative peut être doublé par un message enregistré après lui. Quand l'ordre compte pour une même entité (changements de statut d'un document), passer une clé d'ordonnancement :

```csharp
outboxWriter.Enqueue(new StatutMessage(documentId, "Transmis"), documentId.ToString());
await outboxWriter.EnqueueIsolatedAsync(new StatutMessage(documentId, "Sent"), documentId.ToString(), cancellationToken);
```

Contrat :

- la clé (`ordering_key`, 200 caractères maximum, non vide) est libre : identifiant de l'entité concernée, éventuellement préfixé (`"facture:42"`) si plusieurs familles de messages partagent la table. Une clé vide ou trop longue lève une `KrosoftTechnicalException` à l'écriture ;
- un message qui a une clé n'est pris en bail que si **aucun autre message de même clé, non envoyé** (`Pending`, y compris sous bail ou en attente de nouvelle tentative, ou `PermanentFailure`), n'est antérieur selon `(created_at, id)`. L'`id` (Guid v7) départage deux messages enregistrés au même instant, sans garantir leur ordre d'écriture (voir « Limites ») ;
- les messages de clés différentes, et les messages sans clé, sont traités indépendamment, comme avant ;
- le handler reçoit la clé dans `OutboxMessageContext.OrderingKey`.

Conséquences :

| Cas | Effet sur la clé |
|---|---|
| Tête en attente de nouvelle tentative | Les suivants attendent qu'elle passe (ou passe en échec définitif) |
| Tête en `PermanentFailure` | **Clé bloquée** jusqu'à `IOutboxAdmin.RequeueAsync` ou `IOutboxAdmin.DeleteAsync` sur ce message |
| Tête sous bail d'une instance | Aucune autre instance ne prend un message de la clé : deux messages de même clé ne sont jamais traités en parallèle |
| Handler absent pour la tête | Comme un échec définitif : clé bloquée |

`IOutboxAdmin.CountBlockedAsync` compte les messages `Pending` bloqués derrière une tête en échec définitif, à exposer en supervision pour rendre le blocage visible.

La sélection reste une seule requête SQL : un `NOT EXISTS` corrélé sur la table, servi par l'index `ix_outbox_messages_ordering_key_created_at_id` (`ordering_key, created_at, id`), donc borné au nombre de messages d'une clé encore présents dans la table. Elle ne verrouille que les lignes candidates (`FOR UPDATE SKIP LOCKED` ne porte pas sur la sous-requête).

### Migration chez les consommateurs

La version qui introduit la clé ajoute au modèle une colonne et un index : générer une migration EF dans chaque application qui appelle `ApplyOutboxConfiguration`.

```powershell
dotnet ef migrations add AddOutboxOrderingKey
```

La migration doit contenir l'ajout de la colonne `ordering_key` (`varchar(200)`, nullable) et la création de l'index `ix_outbox_messages_ordering_key_created_at_id`. Les messages existants ont une clé `null` : leur comportement ne change pas.

`IOutboxAdmin` gagne `DeleteAsync` et `CountBlockedAsync` : seule une implémentation maison de l'interface (hors mocks) est à compléter.

## Handler

```csharp
public class ErreurHandler(IErreurApiClient client) : IOutboxHandler<ErreurMessage>
{
    public Task HandleAsync(ErreurMessage message, OutboxMessageContext context, CancellationToken cancellationToken) =>
        client.PostErreurAsync(message, idempotencyKey: context.Id, cancellationToken);
}
```

Chaque message est traité dans son propre scope DI. L'état est mis à jour dans un scope séparé : les modifications laissées par un handler en échec ne sont jamais sauvegardées.

## Drain

Toutes les `PollingInterval`, chaque instance :

1. **bail** : dans une transaction, lit au plus `BatchSize` messages `Pending` dont `next_attempt_at` est passé et sans bail en cours, avec `FOR UPDATE SKIP LOCKED` (voir la doc `for-update-skip-locked` de Krosoft.Extensions.Data), puis pose `locked_until` / `locked_by` et commite ;
2. **traitement** : appelle le handler de chaque message, puis met à jour l'état si l'instance détient toujours le bail. Dès que le bail expire, le reste du lot est abandonné : une autre instance peut déjà l'avoir repris.

Tant qu'un bail ramène des messages, un nouveau bail est pris immédiatement : les messages suivants d'une même clé sont traités dans le même passage, sans attendre `PollingInterval`. Plusieurs réplicas peuvent drainer la même table en parallèle.

## Échecs

| Cas | Résultat |
|---|---|
| Succès | `Sent`, `sent_at` renseigné |
| Échec passager | `attempt_count + 1`, `last_error`, `next_attempt_at` = maintenant + `MinRetryDelay × 2^(n-1)`, plafonné à `MaxRetryDelay` |
| Échec définitif, ou `MaxAttempts` atteint | `PermanentFailure`, ligne conservée |
| Aucun handler pour la clé | `PermanentFailure` avec un message explicite |

Le classifieur par défaut (`OutboxFailureClassifier`) considère `KrosoftFunctionalException` et `OutboxPayloadException` (payload illisible) comme définitives, tout le reste comme passager. Pour le remplacer : `services.AddOutboxFailureClassifier<MonClassifieur>()`.

Logs : `Warning` sur un échec passager, `Error` sur un passage en `PermanentFailure`, avec l'`Id` et le type du message.

## Rejeu et purge

- `IOutboxAdmin.RequeueAsync(id)` remet un message `PermanentFailure` en `Pending` (`attempt_count` à 0, nouvelle tentative immédiate).
- `IOutboxAdmin.DeleteAsync(id)` supprime un message `PermanentFailure` (abandon), ce qui débloque sa clé d'ordonnancement.
- `IOutboxAdmin.CountBlockedAsync()` compte les messages bloqués derrière une tête de clé en échec définitif.
- Un processus qui administre l'outbox sans la drainer (API de supervision sans les handlers) appelle `services.AddOutboxAdmin<TContext>()` au lieu de `AddOutbox` : seul `IOutboxAdmin` est enregistré, sans drainer. `AddOutbox` sur un processus sans handlers passerait tous les messages en `PermanentFailure`.
- Les messages `Sent` plus anciens que `SentRetention` sont supprimés toutes les `PurgeInterval`. Les `PermanentFailure` ne sont jamais purgés.

## Options

| Option | Défaut | Rôle |
|---|---|---|
| `PollingInterval` | 10 s | Intervalle entre deux drains |
| `BatchSize` | 50 | Taille d'un lot pris en bail |
| `LeaseDuration` | 5 min | Durée du bail ; doit couvrir le traitement d'un lot |
| `MaxAttempts` | 20 | Tentatives avant échec définitif |
| `MinRetryDelay` / `MaxRetryDelay` | 30 s / 1 h | Délai croissant entre tentatives |
| `SentRetention` | 7 jours | Conservation des messages envoyés |
| `PurgeInterval` | 1 h | Intervalle entre deux purges |
| `InstanceId` | machine + suffixe aléatoire | Valeur de `locked_by` |
| `JsonSerializerOptions` | `JsonSerializerDefaults.Web` | Sérialisation des payloads |

## Limites

- Le package ne dépend d'aucun provider. Sous InMemory (tests), ni transaction ni verrou ; la purge passe par un chargement suivi d'un `RemoveRange`, faute d'`ExecuteDelete`.
- Les messages d'un lot sont traités séquentiellement. Sans clé d'ordonnancement, aucun ordre n'est garanti.
- L'ordre d'une clé est celui de `created_at` à l'écriture, pas celui du commit : si deux transactions concurrentes écrivent la même clé, celle qui commite en premier peut être traitée avant un message plus ancien encore non commité. Écrire les messages d'une même clé séquentiellement (cas d'un consumer qui traite un document à la fois).
- `created_at` vient de l'horloge de chaque processus : entre deux processus, l'ordre suppose des horloges synchronisées.
- Deux messages de même clé dont `created_at` est identique (même tick d'horloge, ou même microseconde une fois stockés sous PostgreSQL) peuvent être traités dans l'ordre inverse de leur écriture : dans une même milliseconde, la partie aléatoire du Guid v7 n'est pas croissante. Le cas reste rare, l'écriture d'un message prenant en général plus d'une microseconde.
- Le départage par `id` suppose un tri des `uuid` dans l'ordre de leurs octets (PostgreSQL, SQLite). SQL Server trie les `uniqueidentifier` autrement.
- SQLite ne compare pas les `DateTimeOffset` : convertir ces colonnes (par exemple `DateTimeOffsetToBinaryConverter`) dans le contexte.
