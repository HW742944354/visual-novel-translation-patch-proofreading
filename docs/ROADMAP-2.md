# 1.7 至 2.0 验收计划

基线为猫猫 v1.6.2，龙龙在 longlong/integration-17-20 集成。每阶段先构建、检查安装卸载和回归，再提交。双方额度均不足才使用鱼鱼。

- 1.7 离线翻译。模型页按需安装，需 Python 3.12 x64、py、curl 和 tar。选择离线协议并保存，停止再重开监听。英中直译，日中实验性英转译。离线不使用在线快译、提示词或备用服务。模型在本机 VNTranslate/mt，安装需要联网，推理无需联网。识别能力仍取决于 OCR、剪贴板或游戏接口。
- 1.8 按文件类型扩展可逆补丁，先校验来源和指令，再写入和恢复。禁止改动受保护的资源。
- 1.9 同一批对白比较离线与在线结果，校对后验证安装和回滚。真实样本与合成测试分别记录。
- 2.0 折叠高级设置、缩减发行包。完整游戏和完整实机补丁两项验收通过才发布正式版。

参考 [LunaTranslator](https://github.com/HIllya51/LunaTranslator) 的输入与翻译引擎分离设计。模型来自 [Argos Translate](https://github.com/argosopentech/argos-translate)，使用 SentencePiece 和 CTranslate2 CPU 推理，不打包权重。
