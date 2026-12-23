import { useState, useEffect } from 'react';
import { useLocation, Link } from 'react-router-dom';
import MenuProducts_27 from '../../components/MenuProducts_27';
import { useGlobalContext_xx } from '../order/Context_27';
import './menu.css';

// 菜單由 C# 後端提供；前後端分開執行時，用 REACT_APP_API_URL 指定後端網址
const menu_url = `${process.env.REACT_APP_API_URL || ''}/api/menu`;

const categories = [
  { id: 'all', name: '全部' },
  { id: 'HotPot', name: '鍋物' },
  { id: 'sideMeal', name: '主食配餐' },
  { id: 'else', name: '單點' },
];

const MenuSupabasePage_27 = () => {
  const { amount, total } = useGlobalContext_xx();
  const [products, setProducts] = useState([]);
  const [category, setCategory] = useState('all');
  const [keyword, setKeyword] = useState('');
  const [status, setStatus] = useState('loading');

  const inputValue = new URLSearchParams(useLocation().search).get('inputValue') || '';
  const query = `?inputValue=${encodeURIComponent(inputValue)}`;

  useEffect(() => {
    const load = async () => {
      try {
        const response = await fetch(menu_url);
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        setProducts(await response.json());
        setStatus('ready');
      } catch (err) {
        console.error('讀取菜單失敗', err);
        setStatus('error');
      }
    };
    load();
  }, []);

  const word = keyword.trim().toLowerCase();
  const visible = products.filter((product) =>
    (category === 'all' || product.category === category) &&
    `${product.title} ${product.chinese}`.toLowerCase().includes(word)
  );

  return (
    <div className='menu-page'>
      <header className='menu-head'>
        <div>
          <h1>菜單</h1>
          <p>{inputValue ? `第 ${inputValue} 桌` : '尚未輸入桌號'}</p>
        </div>
        <Link to={`/choose_page_27${query}`}>回選單</Link>
      </header>

      <div className='menu-tools'>
        <input type='search' value={keyword} onChange={(e) => setKeyword(e.target.value)}
          aria-label='搜尋餐點' placeholder='搜尋餐點，例如：牛、Egg' />
        <div className='menu-tabs'>
          {categories.map(({ id, name }) => (
            <button key={id} type='button' aria-pressed={category === id} onClick={() => setCategory(id)}>{name}</button>
          ))}
        </div>
      </div>

      {status === 'loading' && <p className='menu-note'>菜單載入中…</p>}
      {status === 'error' && <p className='menu-note' role='alert'>菜單暫時讀取不到，請重新整理或洽櫃台。</p>}
      {status === 'ready' && visible.length === 0 && <p className='menu-note'>找不到符合的餐點。</p>}
      <MenuProducts_27 products={visible} />

      <div className='menu-bar'>
        <span>已選 {amount} 份<strong>${total}</strong></span>
        <Link to={`/supa_cart_27${query}`}>確認點餐</Link>
      </div>
    </div>
  );
};

export default MenuSupabasePage_27;
