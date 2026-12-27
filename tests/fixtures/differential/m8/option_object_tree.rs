#![allow(unused, non_snake_case)]
struct Tree { value: i32, left: Option<Box<Tree>>, right: Option<Box<Tree>> }
impl Tree {
    fn new(value: i32) -> Box<Tree> { Box::new(Tree { value, left: None, right: None }) }
    fn Add(&mut self, value: i32) -> bool {
        if value == self.value { return false; }
        if value < self.value {
            if let Some(left) = &mut self.left { return left.Add(value); }
            self.left = Some(Tree::new(value));
            return true;
        }
        if let Some(right) = &mut self.right { return right.Add(value); }
        self.right = Some(Tree::new(value));
        true
    }
    fn Depth(&self) -> i32 { 1 + std::cmp::max(self.left.as_ref().map_or(0, |t| t.Depth()), self.right.as_ref().map_or(0, |t| t.Depth())) }
    fn CutLeft(&mut self) -> Option<Box<Tree>> { let left = std::mem::replace(&mut self.left, None); left }
}
fn main() {
    let mut tree = Tree::new(5);
    for value in [3, 8, 1, 4, 9, 7, 3, 5] { tree.Add(value); }
    let left = tree.CutLeft().unwrap();
    println!("{} {} {}", left.Depth(), tree.Depth(), tree.CutLeft().is_none());
}
