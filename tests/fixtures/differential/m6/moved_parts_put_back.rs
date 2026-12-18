struct Tree { key: i32, left: Option<Box<Tree>>, right: Option<Box<Tree>> }

fn rotate_right(mut tree: Box<Tree>) -> Box<Tree> {
    let Some(mut pivot) = tree.left.take() else { return tree };
    tree.left = pivot.right;
    pivot.right = Some(tree);
    pivot
}

fn mirror(tree: &mut Option<Box<Tree>>) {
    let Some(tree) = tree else { return };
    let left = tree.left.take();
    tree.left = tree.right.take();
    tree.right = left;
    mirror(&mut tree.left);
    mirror(&mut tree.right);
}

fn build(from: i32, to: i32) -> Option<Box<Tree>> {
    if from > to { return None; }
    let middle = (from + to) / 2;
    Some(Box::new(Tree { key: middle, left: build(from, middle - 1), right: build(middle + 1, to) }))
}

fn main() {
    let mut tree = build(1, 6).map(rotate_right);
    mirror(&mut tree);
    let mut tree = tree.unwrap();
    let moved = tree.left;
    let key = tree.key;
    tree.left = None;
    println!("{} {} {}", key, moved.is_some(), tree.left.is_some());
}
