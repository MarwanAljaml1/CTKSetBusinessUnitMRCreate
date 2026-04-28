using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;

namespace CTKSetBusinessUnitMRCreate
{
    public class Validate : IPlugin
    {
        private const string EntityName = "ctkyelo_line";
        private const string ResourceField = "ctkyelo_resource";
        private const string BusinessUnitField = "ctk_businessunit";

        public void Execute(IServiceProvider serviceProvider)
        {
            ITracingService tracing =
                (ITracingService)serviceProvider.GetService(typeof(ITracingService));

            IPluginExecutionContext context =
                (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));

            IOrganizationServiceFactory serviceFactory =
                (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));

            IOrganizationService service =
                serviceFactory.CreateOrganizationService(context.UserId);

            try
            {
                if (!context.InputParameters.Contains("Target") ||
                    !(context.InputParameters["Target"] is Entity target))
                {
                    return;
                }

                if (!string.Equals(target.LogicalName, EntityName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (!string.Equals(context.MessageName, "Create", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(context.MessageName, "Update", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Entity preImage = null;
                if (context.PreEntityImages.Contains("PreImage"))
                {
                    preImage = context.PreEntityImages["PreImage"];
                }

                EntityReference resourceRef = null;

                if (target.Contains(ResourceField))
                {
                    resourceRef = target.GetAttributeValue<EntityReference>(ResourceField);
                }
                else if (preImage != null && preImage.Contains(ResourceField))
                {
                    resourceRef = preImage.GetAttributeValue<EntityReference>(ResourceField);
                }

                // If resource cleared, clear BU too
                if (target.Contains(ResourceField) && resourceRef == null)
                {
                    target[BusinessUnitField] = null;
                    return;
                }

                if (resourceRef == null)
                {
                    return;
                }

                tracing.Trace("Resource Id: " + resourceRef.Id);

                // Step 1: Get linked user from Bookable Resource
                Entity resource = service.Retrieve(
                    "bookableresource",
                    resourceRef.Id,
                    new ColumnSet("userid", "owningbusinessunit")
                );

                EntityReference userRef = resource.GetAttributeValue<EntityReference>("userid");
                EntityReference businessUnitRef = null;

                // Step 2: Get business unit from System User
                if (userRef != null)
                {
                    tracing.Trace("User Id on Resource: " + userRef.Id);

                    Entity user = service.Retrieve(
                        "systemuser",
                        userRef.Id,
                        new ColumnSet("businessunitid")
                    );

                    businessUnitRef = user.GetAttributeValue<EntityReference>("businessunitid");

                    tracing.Trace("Business Unit from User: " +
                        (businessUnitRef != null ? businessUnitRef.Name : "NULL"));
                }
                else
                {
                    // Optional fallback if resource has no user
                    businessUnitRef = resource.GetAttributeValue<EntityReference>("owningbusinessunit");

                    tracing.Trace("Resource has no user. Fallback owningbusinessunit: " +
                        (businessUnitRef != null ? businessUnitRef.Name : "NULL"));
                }

                if (businessUnitRef != null)
                {
                    target[BusinessUnitField] = new EntityReference("businessunit", businessUnitRef.Id)
                    {
                        Name = businessUnitRef.Name
                    };
                }
                else
                {
                    target[BusinessUnitField] = null;
                }
            }
            catch (Exception ex)
            {
                tracing.Trace("SetBusinessUnitFromResource Error: " + ex);
                throw new InvalidPluginExecutionException(
                    "An error occurred while setting Business Unit from Resource.",
                    ex);
            }
        }
    }
}