cmake_minimum_required(VERSION 3.15)
cmake_policy(SET CMP0091 NEW)
project(OpenNativeShare CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded")   # static CRT: no VC++ redistributable needed

add_library(OpenNativeShare SHARED OpenNativeShare.cpp)
target_compile_options(OpenNativeShare PRIVATE /EHsc /permissive- /utf-8)
target_link_libraries(OpenNativeShare PRIVATE WindowsApp)
