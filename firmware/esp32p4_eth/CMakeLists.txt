cmake_minimum_required(VERSION 3.16)

# Build the application component and only the ESP-IDF components it actually
# requires. This keeps the headless network image small and avoids compiling
# unrelated display, Bluetooth, Wi-Fi, and peripheral stacks.
set(COMPONENTS main)
include($ENV{IDF_PATH}/tools/cmake/project.cmake)
project(xytheta_esp32p4_eth)
