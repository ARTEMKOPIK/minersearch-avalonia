using DBase;
using MSearch.Core.Managers;
using MSearch.Core.ThreatObjects;
using NetFwTypeLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace MSearch.Core.Scanners
{
    /// <summary>
    /// Scans ALL Windows Firewall rules.
    /// Filtering and marking is the analyzer's job.
    /// </summary>
    public class FirewallScanner : IThreatScanner
    {
        public IEnumerable<IThreatObject> Scan(CancellationToken token)
        {
            List<IThreatObject> results = new List<IThreatObject>();

            try
            {
                Type typeFWPolicy2 = Type.GetTypeFromProgID(MSData.GetInstance.consts[MSKeys.FwPolicyProgId]);
                if (typeFWPolicy2 == null) return results;

                dynamic fwPolicy2 = Activator.CreateInstance(typeFWPolicy2);
                dynamic rules = fwPolicy2.Rules;

                foreach (dynamic rule in rules)
                {
                    token.ThrowIfCancellationRequested();

                    string appName = rule.ApplicationName;
                    if (string.IsNullOrEmpty(appName) || appName.Equals("system", StringComparison.OrdinalIgnoreCase)) continue;

                    ScanActivity.Report(appName);

                    var direction = (NET_FW_RULE_DIRECTION_)(int)rule.Direction;
                    var action = (NET_FW_ACTION_)(int)rule.Action;
                    string protocol = rule.Protocol != null ? rule.Protocol.ToString() : "";

                    results.Add(new FirewallRuleThreatObject(
                        (string)rule.Name,
                        appName,
                        direction,
                        action,
                        protocol));
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                // Игнорируем ошибки доступа к Firewall API
            }

            return results;
        }
    }
}
