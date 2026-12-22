using System.Collections.Generic;
using System.Globalization;

namespace OFFalloutEditor
{
    /// <summary>One command of Fallout's compiled scripts: its name in script sources, how many values it takes, and whether it gives one back.</summary>
    public sealed class ScriptCommand
    {
        public int Code, Args;
        public string Name;
        public bool Gives, Infix;
    }

    /// <summary>
    /// The commands of Fallout 2 and sfall. The numbers follow the engine (Fallout 2 CE) and the tables of sfall's script tools.
    /// </summary>
    public static class ScriptCommands
    {
        // "name values", then "=" when it gives a value or "i" when it stands between two. "@" sets the number, which goes up by one.
        private const string Table =
            "@8033 == 2i;!= 2i;<= 2i;>= 2i;< 2i;> 2i;+ 2i;- 2i;* 2i;/ 2i;% 2i;and 2i;or 2i;bwand 2i;bwor 2i;bwxor 2i;bwnot 1=;floor 1=;not 1=;- 1=;wait 1;cancel 1;cancelAll 0;" +
            "startCritical 0;endCritical 0;sayQuit 0;sayEnd 0;sayStart 0;sayStartPos 1;sayReplyTitle 1;sayGotoReply 1;sayReply 2;sayOption 2;sayMessage 2;sayReplyWindow 5;" +
            "sayOptionWindow 5;sayBorder 2;sayScrollUp 6;sayScrollDown 6;saySetSpacing 1;sayOptionColor 3;sayReplyColor 3;sayRestart 0;sayGetLastPos 0=;sayReplyFlags 1;sayOptionFlags 1;" +
            "sayMessageTimeout 1;createWin 5;deleteWin 1;selectWin 1;resizeWin 5;scaleWin 5;showWin 0;fillWin 3;fillRect 7;fillWin3x3 1;display 1;displayGfx 5;displayRaw 1;" +
            "loadPaletteTable 1;fadeIn 1;fadeOut 1;gotoXY 2;print 1;format 6;printRect 3;setFont 1;setTextFlags 1;setTextColor 3;setHighlightColor 3;stopMovie 0;playMovie 1;" +
            "movieFlags 1;playMovieRect 5;playmoviealpha 2;playMovieAlphaRect 6;addRegion 5=;addRegionFlag 2;addRegionProc 5;addRegionRightProc 3;deleteRegion 1;activateRegion 2;" +
            "checkRegion 1=;addButton 5;addButtonText 2;addButtonFlag 2;addButtonGfx 4;addButtonProc 5;addButtonRightProc 3;deleteButton 1;hideMouse 0;showMouse 0;mouseShape 3;" +
            "refreshMouse 1;setGlobalMouseFunc 4;addNamedEvent 2;addNamedHandler 2;clearNamed 1;signalNamed 1;addKey 2;deleteKey 1;soundPlay 2=;soundPause 1;soundResume 1;soundStop 1;" +
            "soundRewind 1;soundDelete 1;setOneOptPause 1;selectFileList 2=;tokenize 3=;give_exp_points 1;scr_return 1;play_sfx 1;obj_name 1=;sfx_build_open_name 2=;get_pc_stat 1=;" +
            "tile_contains_pid_obj 3=;set_map_start 4;override_map_start 4;has_skill 2=;using_skill 2=;roll_vs_skill 3=;skill_contest 3=;do_check 3=;is_success 1=;is_critical 1=;" +
            "how_much 1=;mark_area_known 3;reaction_influence 3=;random 2=;roll_dice 2=;move_to 3=;create_object_sid 4=;display_msg 1;script_overrides 0;obj_is_carrying_obj_pid 2=;" +
            "tile_contains_obj_pid 3=;self_obj 0=;source_obj 0=;target_obj 0=;dude_obj 0=;obj_being_used_with 0=;local_var 1=;set_local_var 2;map_var 1=;set_map_var 2;global_var 1=;" +
            "set_global_var 2;script_action 0=;obj_type 1=;obj_item_subtype 1=;get_critter_stat 2=;set_critter_stat 3=;animate_stand_obj 1;animate_stand_reverse_obj 1;" +
            "animate_move_obj_to_tile 3;tile_in_tile_rect 5=;attack_complex 8;make_daytime 0;tile_distance 2=;tile_distance_objs 2=;tile_num 1=;tile_num_in_direction 3=;pickup_obj 1;" +
            "drop_obj 1;add_obj_to_inven 2;rm_obj_from_inven 2;wield_obj_critter 2;use_obj 1;obj_can_see_obj 2=;attack 8;start_gdialog 5;end_dialogue 0;dialogue_reaction 1;metarule3 4=;" +
            "set_map_music 2;set_obj_visibility 2;load_map 2;wm_area_set_pos 3;set_exit_grids 5;anim_busy 1=;critter_heal 2=;set_light_level 1;game_time 0=;game_time_in_seconds 0=;" +
            "elevation 1=;kill_critter 2;kill_critter_type 2;critter_dmg 3;add_timer_event 3;rm_timer_event 1;game_ticks 1=;has_trait 3=;destroy_object 1;obj_can_hear_obj 2=;" +
            "game_time_hour 0=;fixed_param 0=;tile_is_visible 1=;dialogue_system_enter 0;action_being_used 0=;critter_state 1=;game_time_advance 1;radiation_inc 2;radiation_dec 2;" +
            "critter_attempt_placement 3=;obj_pid 1=;cur_map_index 0=;critter_add_trait 4=;critter_rm_trait 4=;proto_data 2=;message_str 2=;critter_inven_obj 2=;obj_set_light_level 3;" +
            "world_map 0;inven_cmds 3=;float_msg 3;metarule 2=;anim 3;obj_carrying_pid_obj 2=;reg_anim_func 2;reg_anim_animate 3;reg_anim_animate_reverse 3;reg_anim_obj_move_to_obj 3;" +
            "reg_anim_obj_run_to_obj 3;reg_anim_obj_move_to_tile 3;reg_anim_obj_run_to_tile 3;play_gmovie 1;add_mult_objs_to_inven 3;rm_mult_objs_from_inven 3=;get_month 0=;get_day 0=;" +
            "explosion 3;days_since_visited 0=;gsay_start 0;gsay_end 0;gsay_reply 2;gsay_option 4;gsay_message 3;giq_option 5;poison 2;get_poison 1=;party_add 1;party_remove 1;" +
            "reg_anim_animate_forever 2;critter_injure 2;combat_is_initialized 0=;gdialog_mod_barter 1;difficulty_level 0=;running_burning_guy 0=;inven_unwield 0;obj_is_locked 1=;" +
            "obj_lock 1;obj_unlock 1;obj_is_open 1=;obj_open 1;obj_close 1;game_ui_disable 0;game_ui_enable 0;game_ui_is_disabled 0=;gfade_out 1;gfade_in 1;item_caps_total 1=;" +
            "item_caps_adjust 2=;anim_action_frame 2=;reg_anim_play_sfx 3;critter_mod_skill 3;sfx_build_char_name 3=;sfx_build_ambient_name 1=;sfx_build_interface_name 1=;" +
            "sfx_build_item_name 1=;sfx_build_weapon_name 4=;sfx_build_scenery_name 3=;attack_setup 2;destroy_mult_objs 2=;use_obj_on_obj 2;endgame_slideshow 0;move_obj_inven_to_obj 2;" +
            "endgame_movie 0;obj_art_fid 1=;art_anim 1=;party_member_obj 1=;rotation_to_tile 2=;jam_lock 1;gdialog_set_barter_mod 1;combat_difficulty 0=;obj_on_screen 1=;" +
            "critter_is_fleeing 1=;critter_set_flee_state 2;terminate_combat 0;debug_msg 1;critter_stop_attacking 1;read_byte 1=;read_short 1=;read_int 1=;read_string 1=;" +
            "set_pc_base_stat 2;set_pc_extra_stat 2;get_pc_base_stat 1=;get_pc_extra_stat 1=;set_critter_base_stat 3;set_critter_extra_stat 3;get_critter_base_stat 2=;" +
            "get_critter_extra_stat 2=;tap_key 1;get_year 0=;game_loaded 0=;graphics_funcs_available 0=;load_shader 1=;free_shader 1;activate_shader 1;deactivate_shader 1;" +
            "set_global_script_repeat 1;input_funcs_available 0=;key_pressed 1=;set_shader_int 3;set_shader_float 3;set_shader_vector 6;in_world_map 0=;force_encounter 1;" +
            "set_world_map_pos 2;get_world_map_x_pos 0=;get_world_map_y_pos 0=;set_dm_model 1;set_df_model 1;set_movie_path 2;set_perk_image 2;set_perk_ranks 2;set_perk_level 2;" +
            "set_perk_stat 2;set_perk_stat_mag 2;set_perk_skill1 2;set_perk_skill1_mag 2;set_perk_type 2;set_perk_skill2 2;set_perk_skill2_mag 2;set_perk_str 2;set_perk_per 2;" +
            "set_perk_end 2;set_perk_chr 2;set_perk_int 2;set_perk_agl 2;set_perk_lck 2;set_perk_name 2;set_perk_desc 2;set_pipboy_available 1;get_kill_counter 1=;mod_kill_counter 2;" +
            "get_perk_owed 0=;set_perk_owed 1;get_perk_available 1=;get_critter_current_ap 1=;set_critter_current_ap 2;active_hand 0=;toggle_active_hand 0;set_weapon_knockback 3;" +
            "set_target_knockback 3;set_attacker_knockback 3;remove_weapon_knockback 1;remove_target_knockback 1;remove_attacker_knockback 1;set_global_script_type 1;" +
            "available_global_script_types 0=;set_sfall_global 2;get_sfall_global_int 1=;get_sfall_global_float 1=;set_pickpocket_max 1;set_hit_chance_max 1;set_skill_max 1;" +
            "eax_available 0=;set_eax_environment 1;inc_npc_level 1;get_viewport_x 0=;get_viewport_y 0=;set_viewport_x 1;set_viewport_y 1;set_xp_mod 1;set_perk_level_mod 1;" +
            "get_ini_setting 1=;get_shader_version 0=;set_shader_mode 2;get_game_mode 0=;force_graphics_refresh 1;get_shader_texture 2=;set_shader_texture 3;get_uptime 0=;" +
            "set_stat_max 2;set_stat_min 2;set_car_current_town 1;set_pc_stat_max 2;set_pc_stat_min 2;set_npc_stat_max 2;set_npc_stat_min 2;set_fake_perk 4;set_fake_trait 4;" +
            "set_selectable_perk 4;set_perkbox_title 1;hide_real_perks 0;show_real_perks 0;has_fake_perk 1=;has_fake_trait 1=;perk_add_mode 1;clear_selectable_perks 0;" +
            "set_critter_hit_chance_mod 3;set_base_hit_chance_mod 2;set_critter_skill_mod 2;set_base_skill_mod 1;set_critter_pickpocket_mod 3;set_base_pickpocket_mod 2;" +
            "set_pyromaniac_mod 1;apply_heaveho_fix 0;set_swiftlearner_mod 1;set_hp_per_level_mod 1;write_byte 2;write_short 2;write_int 2;call_offset_v0 1;call_offset_v1 2;" +
            "call_offset_v2 3;call_offset_v3 4;call_offset_v4 5;call_offset_r0 1=;call_offset_r1 2=;call_offset_r2 3=;call_offset_r3 4=;call_offset_r4 5=;show_iface_tag 1;" +
            "hide_iface_tag 1;is_iface_tag_active 1=;get_bodypart_hit_modifier 1=;set_bodypart_hit_modifier 2;set_critical_table 5;get_critical_table 4=;reset_critical_table 4;" +
            "get_sfall_arg 0=;set_sfall_return 1;set_unspent_ap_bonus 1;get_unspent_ap_bonus 0=;set_unspent_ap_perk_bonus 1;get_unspent_ap_perk_bonus 0=;init_hook 0=;get_ini_string 1=;" +
            "sqrt 1=;abs 1=;sin 1=;cos 1=;tan 1=;arctan 2=;set_palette 1;remove_script 1;set_script 2;get_script 1=;nb_create_char 0=;fs_create 2=;fs_copy 2=;fs_find 1=;fs_write_byte 2;" +
            "fs_write_short 2;fs_write_int 2;fs_write_float 2;fs_write_string 2;fs_delete 1;fs_size 1=;fs_pos 1=;fs_seek 2;fs_resize 2;get_proto_data 2=;set_proto_data 3;set_self 1;" +
            "register_hook 1;fs_write_bstring 2;fs_read_byte 1=;fs_read_short 1=;fs_read_int 1=;fs_read_float 1=;list_begin 1=;list_next 1=;list_end 1;sfall_ver_major 0=;" +
            "sfall_ver_minor 0=;sfall_ver_build 0=;hero_select_win 1;set_hero_race 1;set_hero_style 1;set_critter_burst_disable 2;get_weapon_ammo_pid 1=;set_weapon_ammo_pid 2;" +
            "get_weapon_ammo_count 1=;set_weapon_ammo_count 2;write_String 2;get_mouse_x 0=;get_mouse_y 0=;get_mouse_buttons 0=;get_window_under_mouse 0=;get_screen_width 0=;" +
            "get_screen_height 0=;stop_game 0;resume_game 0;create_message_window 1;remove_trait 1;get_light_level 0=;refresh_pc_art 0;get_attack_type 0=;force_encounter_with_flags 2;" +
            "set_map_time_multi 1;play_sfall_sound 2=;stop_sfall_sound 1;create_array 2=;set_array 3;get_array 2=;free_array 1;len_array 1=;resize_array 2;temp_array 2=;fix_array 1;" +
            "string_split 2=;list_as_array 1=;atoi 1=;atof 1=;scan_array 2=;get_tile_fid 1=;modified_ini 0=;get_sfall_args 0=;set_sfall_arg 2;force_aimed_shots 1;disable_aimed_shots 1;" +
            "mark_movie_played 1;get_npc_level 1=;set_critter_skill_points 3;get_critter_skill_points 2=;set_available_skill_points 1;get_available_skill_points 0=;" +
            "mod_skill_points_per_level 1;set_perk_freq 1;get_last_target 1=;get_last_attacker 1=;block_combat 1;tile_under_cursor 0=;gdialog_get_barter_mod 0=;set_inven_ap_cost 1;" +
            "substr 3=;strlen 1=;sprintf 2=;charcode 1=;substr 3=;typeof 1=;save_array 2;load_array 1=;array_key 2=;arrayexpr 2=;@825A reg_anim_destroy 1;reg_anim_animate_and_hide 3;" +
            "reg_anim_combat_check 1;reg_anim_light 3;reg_anim_change_fid 3;reg_anim_take_out 3;reg_anim_turn_towards 3;metarule2_explosions 3=;register_hook_proc 2;^ 2i;log 1=;" +
            "exponent 1=;ceil 1=;round 1=;@826B message_str_game 2=;sneak_success 0=;tile_light 2=;obj_blocking_line 3=;obj_blocking_tile 3=;tile_get_objs 2=;party_member_list 1=;" +
            "path_find_to 3=;create_spatial 4=;art_exists 1=;obj_is_carrying_obj 2=;sfall_func0 1=;sfall_func1 2=;sfall_func2 3=;sfall_func3 4=;sfall_func4 5=;sfall_func5 6=;" +
            "sfall_func6 7=;register_hook_proc_spec 2;reg_anim_callback 1;div 2i;sfall_func7 8=;sfall_func8 9=";

        public static readonly Dictionary<int, ScriptCommand> All = Read();

        private static Dictionary<int, ScriptCommand> Read()
        {
            var all = new Dictionary<int, ScriptCommand>();
            int code = 0;
            foreach (string entry in Table.Split(';'))
            {
                string[] p = entry.Split(' ');
                int at = 0;
                if (p[0][0] == '@') { code = int.Parse(p[0].Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture); at = 1; }
                string values = p[at + 1];
                char last = values[values.Length - 1];
                all[code] = new ScriptCommand { Code = code, Name = p[at], Args = int.Parse(values.TrimEnd('=', 'i'), CultureInfo.InvariantCulture), Gives = last == '=' || last == 'i', Infix = last == 'i' };
                code++;
            }
            return all;
        }

        public static string NameOf(int code) { return All.TryGetValue(code, out ScriptCommand c) ? c.Name : ""; }

        /// <summary>The value of a command that is a procedure, counted from 0, or -1. In the file it is only a number.</summary>
        public static int ProcedureArg(string name)
        {
            switch (name)
            {
                case "giq_option": return 3;
                case "gsay_option": return 2;
                case "register_hook_proc": case "register_hook_proc_spec": case "addKey": case "addNamedEvent": case "addNamedHandler": return 1;
                default: return -1;
            }
        }

        /// <summary>The value of a command that is the number of a text file, or -1.</summary>
        public static int TextListArg(string name)
        {
            switch (name)
            {
                case "message_str": case "gsay_reply": case "gsay_option": case "gsay_message": case "start_gdialog": return 0;
                case "giq_option": return 1;
                default: return -1;
            }
        }
    }
}
