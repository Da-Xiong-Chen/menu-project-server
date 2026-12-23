// 外部照片失效時換成本機的備用圖，避免畫面出現破圖
const placeholder = '/menu/images/placeholder.svg';

const showPlaceholder = (event) => {
  const img = event.currentTarget;
  if (!img.src.endsWith(placeholder)) img.src = placeholder;
};

export default showPlaceholder;
