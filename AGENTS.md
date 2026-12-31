# 安装包规范

- 所有最终安装包统一输出到 `D:\Programming\project\pets\nono\release`。
- 每次打包只交付一个 Windows `.exe`，用户双击该文件即可启动 NoNo，无需解压、运行命令或另行启动程序。
- 重新打包时用新包替换旧包。打包结束后，确认 `release` 中恰好只有一个安装包，并验证双击可以启动 NoNo。
