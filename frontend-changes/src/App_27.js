import { BrowserRouter, Routes, Route } from 'react-router-dom';

import HomePage from './pages/HomePage_27';
import ChoosePage from './pages/choose/ChoosePage_27';
import MenuPage from './pages/supabase/MenuSupabasePage_27';
import CartPage from './pages/order/App_27';

const App_27 = () => {
  return (
    <BrowserRouter>
      <Routes>
        <Route path='/' element={<HomePage />} />
        <Route path='/choose_page_27' element={<ChoosePage />} />
        <Route path='/supa_menu_27' element={<MenuPage />} />
        <Route path='/supa_cart_27' element={<CartPage />} />
      </Routes>
    </BrowserRouter>
  );
};

export default App_27;
