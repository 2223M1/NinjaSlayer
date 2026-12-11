# STS2 0.115.0 参考源码恢复

- GDRE Tools 2.7.4 对 Steam 客户端的 Windows PCK 和 sts2.dll 做完整工程恢复；预览版提交 5b7e59a8，宿主 MVID 6672e056-6803-48b0-bd60-8036a84e7fbd。
- 活动目录为相邻源码库的 Slay the Spire 2 v0.111.1 和 Slay the Spire 2 v0.115.0。0.114.0 退出兼容和活动源码目录，旧导出移至本地 maintenance/retired-source-0.114.0，可恢复；共享宿主工具未移动。
- 工具报告恢复 3,988 个脚本，成功转换 4,536 个资源（0 个转换失败）。提取后的工程仅作行为参照；GDRE 末尾尝试构建参考工程时遇到三处反编译产物的 C# 错误，不作为模组构建输入。
- 原版 DLL SHA-256：395dc11003ea6abed934d9ce13cec62c151715b30399a0d7805978a4e3bdbbf0
- 0.115.0 GDRE 日志 SHA-256：c6723fea500e51648610867cde6918a2982ed16d8a204e97b09710306e3fefbd
- 0.114.0 归档 GDRE 日志 SHA-256：172fce2be68bbd5ef3673c4b8b94939f5d70bb1407c3b0bfad5551fe537799a7
