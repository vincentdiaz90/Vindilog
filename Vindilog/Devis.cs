using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
//using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class Devis : BasePlugin
    {
        public Devis(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.Devis,
                PluginAction = ExecutePluginLogicCreatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.Devis,
                PluginAction = ExecutePluginLogicCreatePostOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.Devis,
                PluginAction = ExecutePluginLogicUpdatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.Devis,
                PluginAction = ExecutePluginLogicUpdatePostOp
            });
        }

        public void ExecutePluginLogicCreatePreOp(IServiceProvider serviceProvider)
        {
            // Logique avant création
        }

        public void ExecutePluginLogicCreatePostOp(IServiceProvider serviceProvider)
        {
            // Logique après création
        }

        public void ExecutePluginLogicUpdatePreOp(IServiceProvider serviceProvider)
        {
            // Logique avant modification
        }

        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider)
        {
            // Logique après modification
        }


        private static void CalculerTotauxDevis(IOrganizationService service,Guid devisId)
        {
            // ÉTAPE 1 : Créer une QueryExpression.
            // Table à interroger : vdl_produitdevis.
            //
            // Sélectionner uniquement :
            // - vdl_prixbaseglobalhtaffecte
            // - vdl_coutrevienttotal
            //
            // SDK : QueryExpression, ColumnSet.

            QueryExpression qPrdDevis = new QueryExpression("vdl_produitdevis")
            {
                ColumnSet = new ColumnSet("vdl_prixbaseglobalhtaffecte", "vdl_coutrevienttotal"),
                Criteria = new FilterExpression
                {
                    Conditions = 
                    {
                        new ConditionExpression("statecode", ConditionOperator.Equal, 0),
                        new ConditionExpression("vdl_devisid", ConditionOperator.Equal, devisId)
                    }
                }
            };




            // ÉTAPE 2 : Ajouter deux conditions à la requête.
            //
            // - vdl_devisid doit correspondre à devisId.
            // - statecode doit être égal à 0 (actif).
            //
            // SDK : query.Criteria.AddCondition(...)
            // Opérateur : ConditionOperator.Equal.


            // ÉTAPE 3 : Exécuter la requête Dataverse.
            //
            // SDK : service.RetrieveMultiple(query).
            // Le résultat est un EntityCollection.

            EntityCollection collPrdDevis = service.RetrieveMultiple(qPrdDevis);

            // ÉTAPE 4 : Initialiser deux variables decimal à zéro.
            //
            // - totalHTAvantRemise
            // - totalCoutRevient

            Decimal totalHTAvantRemise =0m, totalCoutRevient = 0m;


            // ÉTAPE 5 : Parcourir les produits de devis récupérés.
            //
            // Utiliser foreach sur la collection Entities.
            //
            // Pour chaque ligne :
            // - Lire vdl_prixbaseglobalhtaffecte.
            // - Lire vdl_coutrevienttotal.
            // - Ajouter les valeurs aux deux totaux.
            //
            // SDK : GetAttributeValue<Money>(...)
            //
            // Attention :
            // - Les champs peuvent être null.
            // - Utiliser 0m lorsqu'un montant est absent.
            // - Lire la propriété Value d'un Money.


            foreach (var lignePrdDevis in collPrdDevis.Entities)
            {
                totalHTAvantRemise += lignePrdDevis.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte")?.Value ?? 0m;
                totalCoutRevient += lignePrdDevis.GetAttributeValue<Money>("vdl_coutrevienttotal")?.Value ?? 0m;
            }

            // ÉTAPE 6 : Préparer une Entity pour mettre à jour le devis.
            //
            // Table : vdl_devis.
            // Identifiant : devisId.
            //
            // SDK : new Entity("vdl_devis", devisId).
            //
            // Affecter :
            // - vdl_prixhtavantremise = totalHTAvantRemise
            // - vdl_coutrevient = totalCoutRevient
            //
            // Les deux colonnes sont de type Devise :
            // utiliser new Money(...).

            Entity updateDevis = new Entity("vdl_devis", devisId);
            updateDevis["vdl_prixhtavantremise"] = new Money(totalHTAvantRemise);
            updateDevis["vdl_coutrevient"] = new Money(totalCoutRevient);

            service.Update(updateDevis);

            // ÉTAPE 7 : Enregistrer les totaux sur le devis parent.
            //
            // SDK : service.Update(...)
        }

    }
}