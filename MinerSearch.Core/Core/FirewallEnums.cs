namespace NetFwTypeLib
{
    // Minimal enums from the Windows Firewall COM type library.
    // The firewall scanners use late-bound COM (dynamic) so no interop assembly is required at build time.
    public enum NET_FW_ACTION_
    {
        NET_FW_ACTION_BLOCK = 0,
        NET_FW_ACTION_ALLOW = 1,
        NET_FW_ACTION_MAX = 2
    }

    public enum NET_FW_RULE_DIRECTION_
    {
        NET_FW_RULE_DIR_IN = 1,
        NET_FW_RULE_DIR_OUT = 2,
        NET_FW_RULE_DIR_MAX = 3
    }
}
