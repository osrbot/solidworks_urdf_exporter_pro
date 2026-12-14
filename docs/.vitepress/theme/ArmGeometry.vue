<script setup lang="ts">
import { computed, ref } from 'vue'
import { useData, withBase } from 'vitepress'

const props = defineProps<{ showBoxes?: boolean }>()
const boxes = ref(!!props.showBoxes)
const { lang } = useData()
const zh = computed(() => lang.value.startsWith('zh'))
const src = computed(() => withBase(boxes.value ? '/screenshots/arm-boxes.png' : '/screenshots/arm-visual.png'))
const alt = computed(() => {
  if (boxes.value) return zh.value
    ? '橙色包围盒覆盖四个 Link，盒角超出圆形底座和圆柱形臂段'
    : 'Orange boxes around four links extend beyond the round base and cylindrical arm segments'
  return zh.value
    ? '灰色底座、蓝色近端臂、青色远端臂和橙色末端'
    : 'Gray base, blue proximal link, teal distal link and orange end effector'
})
</script>

<template>
  <div class="arm-example">
    <div class="controls">
      <label>
        <input v-model="boxes" type="checkbox" />
        {{ zh ? '叠加碰撞包围盒' : 'Show collision boxes' }}
      </label>
      <a :href="src" target="_blank" rel="noopener">{{ zh ? '查看原图' : 'Full size' }}</a>
    </div>
    <img :src="src" :alt="alt" width="1600" height="900" loading="lazy" />
  </div>
</template>

<style scoped>
.arm-example {
  margin: 20px 0;
}
.controls, label {
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 44px;
}
.controls {
  flex-wrap: wrap;
  justify-content: space-between;
  font-size: 14px;
}
label {
  cursor: pointer;
  font-weight: 600;
}
input {
  appearance: auto;
  width: 18px;
  height: 18px;
  accent-color: var(--vp-c-brand-1);
  cursor: pointer;
}
input:focus-visible {
  outline: 2px solid var(--vp-c-brand-1);
  outline-offset: 3px;
}
.arm-example img {
  height: auto;
  margin: 0;
}
</style>
