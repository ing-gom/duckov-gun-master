using Ducky.Sdk.Attributes;

namespace GunMaster;

[LanguageSupport("zh", "en", "ko", "zh-hant")]
public static class LK
{
    public static class UI
    {
        /// <summary>
        /// 숙련도 버튼 텍스트
        /// </summary>
        public const string ProficiencyButtonText = "proficiency_button_text";
        
        /// <summary>
        /// 모드 설정 탭 제목
        /// </summary>
        public const string ModOptionTitle = "GunMaster_ModOptionTitle";
        
        // Proficiency Stat Window
        public const string ProficiencyStatWindowTitle = "proficiency_stat_window_title";
        public const string PointsLabel = "proficiency_points_label";
        public const string ManualMode = "proficiency_manual_mode";
        public const string AutoMode = "proficiency_auto_mode";
        public const string TotalExp = "proficiency_total_exp";
        public const string ExpToNextLevel = "proficiency_exp_to_next_level";
        public const string NoStatsAvailable = "proficiency_no_stats_available";
        public const string ResetButton = "proficiency_reset_button";
        public const string CloseButton1 = "proficiency_close_button1";
        public const string ResetTooltipTitle = "proficiency_reset_tooltip_title";
        public const string ResetTooltipDescription = "proficiency_reset_tooltip_description";
        public const string ResetTooltipLevel = "proficiency_reset_tooltip_level";
        public const string ResetTooltipCostPerPoint = "proficiency_reset_tooltip_cost_per_point";
        public const string ResetTooltipInvestedPoints = "proficiency_reset_tooltip_invested_points";
        public const string ResetTooltipTotalCost = "proficiency_reset_tooltip_total_cost";
        public const string ResetTooltipNoPoints = "proficiency_reset_tooltip_no_points";
        public const string ResetButtonCost = "proficiency_reset_button_cost";
        public const string ResetButtonNotEnoughMoney = "proficiency_reset_button_not_enough_money";
        
        // Notifications
        public const string NotificationItemNotFound = "proficiency_notification_item_not_found";
        public const string NotificationAutoModeCannotInvest = "proficiency_notification_auto_mode_cannot_invest";
        public const string NotificationStatUpgradeSuccess = "proficiency_notification_stat_upgrade_success";
        public const string NotificationStatUpgradeFailed = "proficiency_notification_stat_upgrade_failed";
        public const string NotificationResetSuccess = "proficiency_notification_reset_success";
        public const string NotificationResetSuccessWithCost = "proficiency_notification_reset_success_with_cost";
        public const string NotificationResetFailed = "proficiency_notification_reset_failed";
        public const string NotificationResetNoPoints = "proficiency_notification_reset_no_points";
        public const string NotificationNotEnoughMoney = "proficiency_notification_not_enough_money";
        
        // Stat Card
        public const string StatCardBoost = "proficiency_stat_card_boost";
        public const string StatCardUpgradeCount = "proficiency_stat_card_upgrade_count";
        public const string StatCardRequiredPoints = "proficiency_stat_card_required_points";
        public const string StatCardTooltipBoost = "proficiency_stat_card_tooltip_boost";
        public const string StatCardTooltipUpgradeCount = "proficiency_stat_card_tooltip_upgrade_count";
        public const string StatCardTooltipNextCost = "proficiency_stat_card_tooltip_next_cost";
        
        // Settings Window
        public const string SettingsWindowTitle = "settings_window_title";
        public const string SettingsToggleEnabled = "settings_toggle_enabled";
        public const string SettingsToggleDisabled = "settings_toggle_disabled";
        
        // Options
        public const string Option_AutoStatAllocation = "Option_AutoStatAllocation";
        public const string Option_OnePointPerInvestment = "Option_OnePointPerInvestment";
        public const string Option_EnhancementMultiplier = "Option_EnhancementMultiplier";
        public const string Option_EnhancementMultiplier_1_0 = "Option_EnhancementMultiplier_1_0";
        public const string Option_EnhancementMultiplier_1_5 = "Option_EnhancementMultiplier_1_5";
        public const string Option_EnhancementMultiplier_2_0 = "Option_EnhancementMultiplier_2_0";
        public const string Option_EnhancementMultiplier_2_5 = "Option_EnhancementMultiplier_2_5";
        public const string Option_EnhancementMultiplier_3_0 = "Option_EnhancementMultiplier_3_0";
        public const string Option_EnhancementMultiplier_5_0 = "Option_EnhancementMultiplier_5_0";
        public const string Option_ExperienceMultiplier = "Option_ExperienceMultiplier";
        public const string Option_ExperienceMultiplier_1_0 = "Option_ExperienceMultiplier_1_0";
        public const string Option_ExperienceMultiplier_1_5 = "Option_ExperienceMultiplier_1_5";
        public const string Option_ExperienceMultiplier_2_0 = "Option_ExperienceMultiplier_2_0";
        public const string Option_ExperienceMultiplier_3_0 = "Option_ExperienceMultiplier_3_0";
        public const string Option_ExperienceMultiplier_5_0 = "Option_ExperienceMultiplier_5_0";
        public const string Option_ExperienceMultiplier_10_0 = "Option_ExperienceMultiplier_10_0";
        
        // Backup & Restore
        public const string Option_SaveWithBackup = "Option_SaveWithBackup";
        public const string Option_RestoreFromBackup = "Option_RestoreFromBackup";
        public const string Option_BackupList = "Option_BackupList";
        public const string Option_BackupRestoreSuccess = "Option_BackupRestoreSuccess";
        public const string Option_BackupRestoreFailed = "Option_BackupRestoreFailed";
        public const string Option_BackupSaveSuccess = "Option_BackupSaveSuccess";
        public const string Option_BackupSaveFailed = "Option_BackupSaveFailed";
        public const string Option_NoBackupFiles = "Option_NoBackupFiles";
        public const string Option_BackupMaintenance = "Option_BackupMaintenance";
        
        // Icon Display Mode
        public const string Option_IconDisplayMode = "Option_IconDisplayMode";
        public const string Option_IconDisplayMode_Disabled = "Option_IconDisplayMode_Disabled";
        public const string Option_IconDisplayMode_Right = "Option_IconDisplayMode_Right";
        public const string Option_IconDisplayMode_Left = "Option_IconDisplayMode_Left";
        
        // Level Limit Mode
        public const string Option_LevelLimitMode = "Option_LevelLimitMode";
        public const string Option_LevelLimitMode_Unlimited = "Option_LevelLimitMode_Unlimited";
        public const string Option_LevelLimitMode_50 = "Option_LevelLimitMode_50";
        public const string Option_LevelLimitMode_100 = "Option_LevelLimitMode_100";
        
        // Stat Window Hotkey
        public const string Option_StatWindowHotkey = "Option_StatWindowHotkey";
        public const string Option_EnableKKeyShortcut = "Option_EnableKKeyShortcut";
        public const string Option_EnableHKeyShortcut = "Option_EnableHKeyShortcut";
        
        // Key Code Display Names
        public const string Key_LeftCtrl = "Key_LeftCtrl";
        public const string Key_RightCtrl = "Key_RightCtrl";
        public const string Key_LeftShift = "Key_LeftShift";
        public const string Key_RightShift = "Key_RightShift";
        public const string Key_LeftAlt = "Key_LeftAlt";
        public const string Key_RightAlt = "Key_RightAlt";
        public const string Key_Return = "Key_Return";
        public const string Key_Backspace = "Key_Backspace";
        public const string Key_Space = "Key_Space";
        public const string Key_MouseLeft = "Key_MouseLeft";
        public const string Key_MouseRight = "Key_MouseRight";
        public const string Key_MouseMiddle = "Key_MouseMiddle";
        
        // Player Proficiency Window
        public const string PagePrev = "proficiency_page_prev";
        public const string PageNext = "proficiency_page_next";
        public const string GoalDefault = "proficiency_goal_default";
        public const string GoalTotalKills = "proficiency_goal_total_kills";
        public const string GoalTotalHeadshots = "proficiency_goal_total_headshots";
        public const string GoalTotalMeleeAttacks = "proficiency_goal_total_melee_attacks";
        public const string GoalTotalRocketAttacks = "proficiency_goal_total_rocket_attacks";
        public const string GoalTotalDamage = "proficiency_goal_total_damage";
        public const string GoalAchieved = "proficiency_goal_achieved";
        public const string GoalNotAchieved = "proficiency_goal_not_achieved";
        public const string GoalLevel100 = "proficiency_goal_level_100";
        public const string GoalLevel101 = "proficiency_goal_level_101";
        public const string SidebarTotalKills = "proficiency_sidebar_total_kills";
        public const string SidebarTotalHeadshots = "proficiency_sidebar_total_headshots";
        public const string SidebarTotalMeleeAttacks = "proficiency_sidebar_total_melee_attacks";
        public const string SidebarTotalDamage = "proficiency_sidebar_total_damage";
        public const string SidebarWeaponsAt100 = "proficiency_sidebar_weapons_at_100";
        public const string SidebarMaxDamageRecord = "proficiency_sidebar_max_damage_record";
        
        // Detail View
        public const string DetailBack = "proficiency_detail_back";
        public const string DetailMaxLevel = "proficiency_detail_max_level";
        public const string DetailMaxLevelAlt = "proficiency_detail_max_level_alt";
        public const string DetailKills = "proficiency_detail_kills";
        public const string DetailDamage = "proficiency_detail_damage";
        public const string DetailHeadshots = "proficiency_detail_headshots";
        public const string DetailMeleeAttacks = "proficiency_detail_melee_attacks";
        public const string StatBoost40 = "proficiency_stat_boost_40";
        public const string StatBoost50 = "proficiency_stat_boost_50";
        
        // Tooltips
        public const string TooltipMaxLevel = "proficiency_tooltip_max_level";
        public const string TooltipExpBonus = "proficiency_tooltip_exp_bonus";
        public const string TooltipExpBonusHalf = "proficiency_tooltip_exp_bonus_half";
        public const string TooltipExpBonusMax = "proficiency_tooltip_exp_bonus_max";
        public const string TooltipExpBonusCurrent = "proficiency_tooltip_exp_bonus_current";
        
        // Notifications
        public const string NotificationGoalAchievedStat = "proficiency_notification_goal_achieved_stat";
        public const string NotificationGoalAchievedLevel100 = "proficiency_notification_goal_achieved_level_100";
        public const string NotificationGoalAchievedLevel101 = "proficiency_notification_goal_achieved_level_101";
        public const string NotificationGoalAchievedLevel = "proficiency_notification_goal_achieved_level";
        public const string NotificationGoalAchievedLevelGeneric = "proficiency_notification_goal_achieved_level_generic";
        public const string NotificationGoalAchievedTotalKills = "proficiency_notification_goal_achieved_total_kills";
        public const string NotificationGoalAchievedTotalHeadshots = "proficiency_notification_goal_achieved_total_headshots";
        public const string NotificationGoalAchievedTotalMelee = "proficiency_notification_goal_achieved_total_melee";
        public const string NotificationGoalAchievedTotalRocket = "proficiency_notification_goal_achieved_total_rocket";
        public const string NotificationGoalAchievedTotalDamage = "proficiency_notification_goal_achieved_total_damage";
        
        // Goal Gauge
        public const string GaugeAllWeapons = "proficiency_gauge_all_weapons";
        public const string GaugeWeaponType = "proficiency_gauge_weapon_type";
        
        // Search & UI
        public const string SearchLabel = "proficiency_search_label";
        public const string CloseWindow = "proficiency_close_window";
        public const string WeaponStatsTitle = "proficiency_weapon_stats_title";
        public const string NoStatsData = "proficiency_no_stats_data";
        public const string NoItemsRegistered = "proficiency_no_items_registered";
        public const string HelpKeyClose = "proficiency_help_key_close";
        public const string SidebarTotalStats = "proficiency_sidebar_total_stats";
        public const string MilestoneRecordTitle = "proficiency_milestone_record_title";
        
        // Experience Inheritance (경험치 이전)
        public const string ExperienceInheritanceTitle = "experience_inheritance_title";
        public const string ExperienceInheritanceSourceInfo = "experience_inheritance_source_info";
        public const string ExperienceInheritanceSource = "experience_inheritance_source";
        public const string ExperienceInheritanceTarget = "experience_inheritance_target";
        public const string ExperienceInheritanceSourceEmpty = "experience_inheritance_source_empty";
        public const string ExperienceInheritanceTargetEmpty = "experience_inheritance_target_empty";
        public const string ExperienceInheritancePreviewTitle = "experience_inheritance_preview_title";
        public const string ExperienceInheritancePreviewSource = "experience_inheritance_preview_source";
        public const string ExperienceInheritancePreviewTarget = "experience_inheritance_preview_target";
        public const string ExperienceInheritancePreviewTransfer = "experience_inheritance_preview_transfer";
        public const string ExperienceInheritancePreviewAfter = "experience_inheritance_preview_after";
        public const string ExperienceInheritancePreviewWarning = "experience_inheritance_preview_warning";
        public const string ExperienceInheritancePreviewEmpty = "experience_inheritance_preview_empty";
        public const string ExperienceInheritancePreviewError = "experience_inheritance_preview_error";
        public const string ExperienceInheritanceTransfer = "experience_inheritance_transfer";
        public const string ExperienceInheritanceReset = "experience_inheritance_reset";
        public const string ExperienceInheritanceCloseButton = "experience_inheritance_close_button";
        public const string ExperienceInheritanceSourceInfo30 = "experience_inheritance_source_info_30";
        public const string ExperienceInheritanceSortHigh = "experience_inheritance_sort_high";
        public const string ExperienceInheritanceSortLow = "experience_inheritance_sort_low";
        public const string ExperienceInheritanceFilterInventoryOnly = "experience_inheritance_filter_inventory_only";
        public const string ExperienceInheritanceFilterAll = "experience_inheritance_filter_all";
        public const string ExperienceInheritanceSourceLabel = "experience_inheritance_source_label";
        public const string ExperienceInheritanceTargetLabel = "experience_inheritance_target_label";
        public const string ExperienceInheritanceSelectAll = "experience_inheritance_select_all";
        public const string ExperienceInheritanceTargetEmptyFirst = "experience_inheritance_target_empty_first";
        public const string ExperienceInheritanceTargetEmptySelect = "experience_inheritance_target_empty_select";
        public const string ExperienceInheritancePreviewTitleNew = "experience_inheritance_preview_title_new";
        public const string ExperienceInheritancePreviewSourceLabel = "experience_inheritance_preview_source_label";
        public const string ExperienceInheritancePreviewTargetLabel = "experience_inheritance_preview_target_label";
        public const string ExperienceInheritancePreviewTransferLabel = "experience_inheritance_preview_transfer_label";
        public const string ExperienceInheritancePreviewAfterLabel = "experience_inheritance_preview_after_label";
        public const string ExperienceInheritancePreviewWarningNew = "experience_inheritance_preview_warning_new";
        public const string ExperienceInheritanceRatioSameWeapon = "experience_inheritance_ratio_same_weapon";
        public const string ExperienceInheritanceRatioSameType = "experience_inheritance_ratio_same_type";
        public const string ExperienceInheritanceRatioDifferent = "experience_inheritance_ratio_different";
        public const string ExperienceInheritanceWarningSameWeapon = "experience_inheritance_warning_same_weapon";
        public const string ExperienceInheritanceWarningSameType = "experience_inheritance_warning_same_type";
        public const string ExperienceInheritanceWarningDifferent = "experience_inheritance_warning_different";
        public const string ExperienceInheritancePerfectTransfer = "experience_inheritance_perfect_transfer";
        public const string ExperienceInheritanceGreatSuccess = "experience_inheritance_great_success";
        public const string ExperienceInheritanceExpectedValue = "experience_inheritance_expected_value";
        public const string ExperienceInheritanceCompleted = "experience_inheritance_completed";
        public const string ExperienceInheritanceLevelLabel = "experience_inheritance_level_label";
        public const string ExperienceInheritanceResetStatus = "experience_inheritance_reset_status";
        public const string ExperienceInheritanceTransferredXP = "experience_inheritance_transferred_xp";
        public const string ExperienceInheritanceReceivedXP = "experience_inheritance_received_xp";
        
        // Points Label with Free Points
        public const string PointsLabelWithFree = "proficiency_points_label_with_free";
        
        // Kill Master Goals
        public const string GoalNameKillMasterSmg = "proficiency_goal_name_kill_master_smg";
        public const string GoalDescKillMasterSmg = "proficiency_goal_desc_kill_master_smg";
        public const string GoalNameKillMasterAr = "proficiency_goal_name_kill_master_ar";
        public const string GoalDescKillMasterAr = "proficiency_goal_desc_kill_master_ar";
        public const string GoalNameKillMasterSht = "proficiency_goal_name_kill_master_sht";
        public const string GoalDescKillMasterSht = "proficiency_goal_desc_kill_master_sht";
        public const string GoalNameKillMasterBr = "proficiency_goal_name_kill_master_br";
        public const string GoalDescKillMasterBr = "proficiency_goal_desc_kill_master_br";
        public const string GoalNameKillMasterSnp = "proficiency_goal_name_kill_master_snp";
        public const string GoalDescKillMasterSnp = "proficiency_goal_desc_kill_master_snp";
        public const string GoalNameKillMasterMag = "proficiency_goal_name_kill_master_mag";
        public const string GoalDescKillMasterMag = "proficiency_goal_desc_kill_master_mag";
        public const string GoalNameKillMasterPst = "proficiency_goal_name_kill_master_pst";
        public const string GoalDescKillMasterPst = "proficiency_goal_desc_kill_master_pst";
        public const string GoalNameKillMasterArr = "proficiency_goal_name_kill_master_arr";
        public const string GoalDescKillMasterArr = "proficiency_goal_desc_kill_master_arr";
        public const string GoalNameKillMasterPws = "proficiency_goal_name_kill_master_pws";
        public const string GoalDescKillMasterPws = "proficiency_goal_desc_kill_master_pws";
        public const string GoalNameKillMasterMelee = "proficiency_goal_name_kill_master_melee";
        public const string GoalDescKillMasterMelee = "proficiency_goal_desc_kill_master_melee";
        
        // Headshot Master Goals
        public const string GoalNameHeadshotMasterSnp = "proficiency_goal_name_headshot_master_snp";
        public const string GoalDescHeadshotMasterSnp = "proficiency_goal_desc_headshot_master_snp";
        public const string GoalNameHeadshotMasterMag = "proficiency_goal_name_headshot_master_mag";
        public const string GoalDescHeadshotMasterMag = "proficiency_goal_desc_headshot_master_mag";
        public const string GoalNameHeadshotMasterSht = "proficiency_goal_name_headshot_master_sht";
        public const string GoalDescHeadshotMasterSht = "proficiency_goal_desc_headshot_master_sht";
        public const string GoalNameHeadshotMasterArr = "proficiency_goal_name_headshot_master_arr";
        public const string GoalDescHeadshotMasterArr = "proficiency_goal_desc_headshot_master_arr";
        public const string GoalNameHeadshotMasterPws = "proficiency_goal_name_headshot_master_pws";
        public const string GoalDescHeadshotMasterPws = "proficiency_goal_desc_headshot_master_pws";
        public const string GoalNameHeadshotMasterPst = "proficiency_goal_name_headshot_master_pst";
        public const string GoalDescHeadshotMasterPst = "proficiency_goal_desc_headshot_master_pst";
        public const string GoalNameHeadshotMasterAr = "proficiency_goal_name_headshot_master_ar";
        public const string GoalDescHeadshotMasterAr = "proficiency_goal_desc_headshot_master_ar";
        public const string GoalNameHeadshotMasterSmg = "proficiency_goal_name_headshot_master_smg";
        public const string GoalDescHeadshotMasterSmg = "proficiency_goal_desc_headshot_master_smg";
        public const string GoalNameHeadshotMasterBr = "proficiency_goal_name_headshot_master_br";
        public const string GoalDescHeadshotMasterBr = "proficiency_goal_desc_headshot_master_br";
        
        // Melee Attack Master Goals
        public const string GoalNameMeleeAttackMaster = "proficiency_goal_name_melee_attack_master";
        public const string GoalDescMeleeAttackMaster = "proficiency_goal_desc_melee_attack_master";
        
        // Damage Master Goals
        public const string GoalNameDamageMasterSmg = "proficiency_goal_name_damage_master_smg";
        public const string GoalDescDamageMasterSmg = "proficiency_goal_desc_damage_master_smg";
        public const string GoalNameDamageMasterAr = "proficiency_goal_name_damage_master_ar";
        public const string GoalDescDamageMasterAr = "proficiency_goal_desc_damage_master_ar";
        public const string GoalNameDamageMasterBr = "proficiency_goal_name_damage_master_br";
        public const string GoalDescDamageMasterBr = "proficiency_goal_desc_damage_master_br";
        public const string GoalNameDamageMasterSht = "proficiency_goal_name_damage_master_sht";
        public const string GoalDescDamageMasterSht = "proficiency_goal_desc_damage_master_sht";
        public const string GoalNameDamageMasterMag = "proficiency_goal_name_damage_master_mag";
        public const string GoalDescDamageMasterMag = "proficiency_goal_desc_damage_master_mag";
        public const string GoalNameDamageMasterPws = "proficiency_goal_name_damage_master_pws";
        public const string GoalDescDamageMasterPws = "proficiency_goal_desc_damage_master_pws";
        public const string GoalNameDamageMasterMelee = "proficiency_goal_name_damage_master_melee";
        public const string GoalDescDamageMasterMelee = "proficiency_goal_desc_damage_master_melee";
        public const string GoalNameDamageMasterPst = "proficiency_goal_name_damage_master_pst";
        public const string GoalDescDamageMasterPst = "proficiency_goal_desc_damage_master_pst";
        public const string GoalNameDamageMasterArr = "proficiency_goal_name_damage_master_arr";
        public const string GoalDescDamageMasterArr = "proficiency_goal_desc_damage_master_arr";
        public const string GoalNameDamageMasterSnp = "proficiency_goal_name_damage_master_snp";
        public const string GoalDescDamageMasterSnp = "proficiency_goal_desc_damage_master_snp";
        public const string GoalNameDamageMasterRocket150k = "proficiency_goal_name_damage_master_rocket_150k";
        public const string GoalDescDamageMasterRocket150k = "proficiency_goal_desc_damage_master_rocket_150k";
        public const string GoalNameDamageMasterRocket300k = "proficiency_goal_name_damage_master_rocket_300k";
        public const string GoalDescDamageMasterRocket300k = "proficiency_goal_desc_damage_master_rocket_300k";
        public const string GoalNameRocketAttackMaster = "proficiency_goal_name_rocket_attack_master";
        public const string GoalDescRocketAttackMaster = "proficiency_goal_desc_rocket_attack_master";
    }
}

