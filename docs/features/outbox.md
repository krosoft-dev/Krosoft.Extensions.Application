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

Un lot plein déclenche immédiatement un nouveau bail. Plusieurs réplicas peuvent drainer la même table en parallèle.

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
- Les messages d'un lot sont traités séquentiellement ; aucun ordre n'est garanti entre deux instances.
