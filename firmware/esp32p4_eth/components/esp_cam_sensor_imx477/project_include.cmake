if(CONFIG_CAMERA_IMX477)
    idf_build_set_property(
        ESP_IPA_JSON_CONFIG_FILE_PATH
        "${CMAKE_CURRENT_LIST_DIR}/cfg/imx477_default.json"
        APPEND
    )
endif()
